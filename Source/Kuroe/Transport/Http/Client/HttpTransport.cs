using System.Net.Http.Headers;
using System.Text;
using ErrorOr;
using Kuroe.Transport.Contract;
using Kuroe.Transport.Http.Protocol;

namespace Kuroe.Transport.Http.Client;

/// <summary>HTTP 与 SSE 传输实现：请求按协议操作名映射为方法与路径，事件流断线后自动重连并退避。</summary>
/// <remarks>以基础地址与可选 HttpClient 建立 HTTP 传输。</remarks>
/// <param name="baseAddress">服务端基础地址。</param>
/// <param name="client">请求客户端，未给出时内部建立并由本对象释放。</param>
/// <param name="reconnectDelay">事件流断开后的首次重连间隔，后续按指数退避。</param>
public sealed class HttpTransport(Uri baseAddress, HttpClient? client = null, TimeSpan? reconnectDelay = null) : ITransport
{
    private readonly HttpClient _client = client ?? new HttpClient();
    private readonly bool _ownsClient = client is null;
    private readonly Uri _baseAddress = baseAddress;
    private readonly TimeSpan _reconnectDelay = reconnectDelay ?? TimeSpan.FromSeconds(1);
    private TransportConnectionState _connection = TransportConnectionState.Disconnected;

    /// <inheritdoc/>
    public TransportConnectionState Connection => _connection;

    /// <inheritdoc/>
    public event Action<TransportConnectionChange>? ConnectionChanged;

    /// <inheritdoc/>
    public async Task<ErrorOr<TransportReply>> SendAsync(
        TransportRequest request,
        CancellationToken cancellationToken = default)
    {
        ErrorOr<(string Method, string Path)> route = Route(request.Operation);
        if (route.IsError)
        {
            return route.ErrorsOrEmptyList;
        }

        using HttpRequestMessage message = new(new HttpMethod(route.Value.Method), BuildUri(route.Value.Path));
        if (request.Content is not null)
        {
            message.Content = new ByteArrayContent(request.Content);
            message.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        }
        else if (request.Body is not null)
        {
            message.Content = new StringContent(request.Body, Encoding.UTF8, "application/json");
        }

        try
        {
            using HttpResponseMessage response = await _client.SendAsync(
                message,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken).ConfigureAwait(false);
            if (response.Content.Headers.ContentType?.MediaType == "application/octet-stream")
            {
                byte[] binary = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
                return new TransportReply(response.IsSuccessStatusCode, string.Empty, binary);
            }

            string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return new TransportReply(response.IsSuccessStatusCode, body);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return [Error.Failure(TransportErrorCodes.Timeout, "请求超时。")];
        }
        catch (HttpRequestException ex)
        {
            return [Error.Failure(TransportErrorCodes.Connection, $"连接失败：{ex.Message}")];
        }
    }

    /// <inheritdoc/>
    public Task<ErrorOr<ITransportEventFeed>> OpenEventsAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult<ErrorOr<ITransportEventFeed>>(
            new HttpEventStream(this, _client, BuildUri("/api/events"), _reconnectDelay, cancellationToken));
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        if (_ownsClient)
        {
            _client.Dispose();
        }

        return ValueTask.CompletedTask;
    }

    private Uri BuildUri(string path)
    {
        string prefix = _baseAddress.AbsolutePath.TrimEnd('/');

        return new Uri(_baseAddress, $"{prefix}/{path.TrimStart('/')}");
    }

    private static ErrorOr<(string Method, string Path)> Route(string operation)
    {
        if (!ProtocolOperations.TrySplit(operation, out string method, out string path))
        {
            return [Error.Failure(TransportErrorCodes.Invalid, $"操作名不合法：{operation}。")];
        }

        int query = path.IndexOf('?', StringComparison.Ordinal);
        string routePath = query >= 0 ? path[..query] : path;
        string routeQuery = query >= 0 ? path[query..] : string.Empty;

        return (method, routePath + routeQuery);
    }

    private void SetConnection(TransportConnectionState state)
    {
        if (_connection == state)
        {
            return;
        }

        _connection = state;
        ConnectionChanged?.Invoke(new TransportConnectionChange(state));
    }

    /// <summary>事件流重连的下一次退避间隔：首次间隔逐次翻倍，上限三十秒。</summary>
    internal static TimeSpan NextReconnectDelay(TimeSpan delay)
    {
        TimeSpan cap = delay > MaxReconnectDelay ? delay : MaxReconnectDelay;

        return delay >= cap / 2 ? cap : TimeSpan.FromTicks(delay.Ticks * 2);
    }

    private static readonly TimeSpan MaxReconnectDelay = TimeSpan.FromSeconds(30);

    private sealed class HttpEventStream(
        HttpTransport transport,
        HttpClient client,
        Uri uri,
        TimeSpan delay,
        CancellationToken cancellation) : ITransportEventFeed
    {
        private readonly HttpTransport _transport = transport;
        private readonly HttpClient _client = client;
        private readonly Uri _uri = uri;
        private readonly TimeSpan _delay = delay;
        private readonly CancellationToken _cancellation = cancellation;
        private readonly CancellationTokenSource _loop = new();

        public async IAsyncEnumerable<TransportEvent> ReadAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _cancellation);
            TimeSpan delay = _delay;
            while (!linked.IsCancellationRequested)
            {
                using HttpResponseMessage? response = await TryConnectAsync(linked.Token).ConfigureAwait(false);
                if (response is null)
                {
                    _transport.SetConnection(TransportConnectionState.Reconnecting);
                    await Task.Delay(delay, linked.Token).ConfigureAwait(false);
                    delay = NextReconnectDelay(delay);
                    continue;
                }

                delay = _delay;
                _transport.SetConnection(TransportConnectionState.Connected);
                await using Stream stream = await response.Content.ReadAsStreamAsync(linked.Token).ConfigureAwait(false);
                using StreamReader reader = new(stream, Encoding.UTF8);
                string? eventName = null;
                StringBuilder data = new();
                long? sequence = null;
                while (!linked.IsCancellationRequested)
                {
                    string? line = await reader.ReadLineAsync(linked.Token).ConfigureAwait(false);
                    if (line is null)
                    {
                        break;
                    }

                    if (line.Length == 0)
                    {
                        if (eventName is not null)
                        {
                            yield return new TransportEvent(eventName, data.ToString(), sequence);
                        }

                        eventName = null;
                        data.Clear();
                        sequence = null;
                        continue;
                    }

                    if (line.StartsWith("event:", StringComparison.Ordinal))
                    {
                        eventName = line["event:".Length..].Trim();
                    }
                    else if (line.StartsWith("data:", StringComparison.Ordinal))
                    {
                        if (data.Length > 0)
                        {
                            data.Append('\n');
                        }

                        data.Append(line["data:".Length..].Trim());
                    }
                    else if (line.StartsWith("id:", StringComparison.Ordinal)
                        && long.TryParse(line["id:".Length..].Trim(), out long id))
                    {
                        sequence = id;
                    }
                }

                _transport.SetConnection(TransportConnectionState.Reconnecting);
                await Task.Delay(delay, linked.Token).ConfigureAwait(false);
                delay = NextReconnectDelay(delay);
            }
        }

        public ValueTask DisposeAsync()
        {
            _loop.Cancel();
            _loop.Dispose();
            return ValueTask.CompletedTask;
        }

        private async Task<HttpResponseMessage?> TryConnectAsync(CancellationToken cancellationToken)
        {
            try
            {
                using HttpRequestMessage request = new(HttpMethod.Get, _uri);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
                HttpResponseMessage response = await _client.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    response.Dispose();
                    return null;
                }

                return response;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (HttpRequestException)
            {
                return null;
            }
        }
    }
}
