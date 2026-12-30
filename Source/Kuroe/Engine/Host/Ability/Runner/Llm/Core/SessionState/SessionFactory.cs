using ErrorOr;
using Kuroe.Host.Ability.Runner.Llm.Tool;
using Kuroe.Host.Ability.Runner.Contract;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Host.Ability.Runner.Llm.SessionState;

/// <summary>会话装配入口。执行器经它取会话，内部实现类型不外露。</summary>
/// <remarks>按模型接入、工具面与 MAF 会话建立一次执行。</remarks>
public sealed class SessionFactory(
    IModelAccess access,
    IToolFactory tools,
    IToolJson json,
    TimeProvider time) : IDisposable
{
    private readonly ClientProvider _clients = new(access);
    private readonly IToolFactory _tools = tools;
    private readonly IToolJson _json = json;
    private readonly TimeProvider _time = time;

    /// <summary>一次执行的会话，工具函数与历史都由执行输入给出。带恢复载荷时恢复 MAF 会话，接续历史时恢复后追加本轮输入。</summary>
    internal async Task<ErrorOr<IConversation>> ForExecutionAsync(
        IExecutionRequestEntry requests,
        LlmExecutionParameters parameters,
        LlmAgentSessionPayload? restored,
        LlmAgentSessionPayload? seeded,
        CancellationToken cancellationToken)
    {
        ExecutionHistory history = new(requests.Request, parameters);
        if (history.Model is not { } model)
        {
            return [ModelErrors.ModelNotSelected()];
        }

        ErrorOr<ResolvedClient> resolved = _clients.Resolve(model);
        if (resolved.IsError)
        {
            return [.. resolved.Errors];
        }

        InMemoryChatHistoryProvider provider = new(new InMemoryChatHistoryProviderOptions());
        ExecutionChatClient executionClient = new(resolved.Value.Client, requests);
        ErrorOr<ToolProvision> provision = await _tools
            .CreateAsync(requests, parameters, cancellationToken)
            .ConfigureAwait(false);
        if (provision.IsError)
        {
            return [.. provision.ErrorsOrEmptyList];
        }

        ToolProvision createdProvision = provision.Value;
        ToolSet tools = new(createdProvision.Functions, _json);
        IAsyncDisposable? disposal = createdProvision.Disposal;
        try
        {
            ChatClientAgent agent = CreateAgent(
                executionClient,
                provider,
                history.SystemPrompt,
                tools.Build(requests, createdProvision.Paths, _time));

            if (restored is not null)
            {
                ErrorOr<IConversation> resumed = await RestoreAsync(
                    agent,
                    provider,
                    history,
                    requests,
                    executionClient,
                    restored,
                    continuesRound: true,
                    tools,
                    disposal,
                    cancellationToken).ConfigureAwait(false);
                if (resumed.IsError)
                {
                    await DisposeAsync(disposal).ConfigureAwait(false);
                }

                return resumed;
            }

            if (seeded is not null)
            {
                ErrorOr<IConversation> resumed = await RestoreAsync(
                    agent,
                    provider,
                    history,
                    requests,
                    executionClient,
                    seeded,
                    continuesRound: false,
                    tools,
                    disposal,
                    cancellationToken).ConfigureAwait(false);
                if (resumed.IsError)
                {
                    await DisposeAsync(disposal).ConfigureAwait(false);
                }

                return resumed;
            }

            AgentSession created = await agent.CreateSessionAsync(cancellationToken).ConfigureAwait(false);
            List<ChatMessage> initial = [];
            history.LayOut(initial);
            provider.SetMessages(created, initial);

            return new Session(
                agent,
                created,
                provider,
                history,
                requests,
                executionClient,
                restored: false,
                tools,
                disposal);
        }
        catch
        {
            await DisposeAsync(disposal).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>释放执行工具占有的资源，忽略释放上的异常，避免覆盖原本的执行结局。</summary>
    private static async ValueTask DisposeAsync(IAsyncDisposable? disposal)
    {
        if (disposal is null)
        {
            return;
        }

        try
        {
            await disposal.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
            // 释放失败不影响执行结果。
        }
    }

    /// <summary>装配一次执行的模型客户端管线：工具调用在会话内完成，历史按服务调用持久化，失败请求的输入也写入历史。</summary>
    internal static ChatClientAgent CreateAgent(
        IChatClient executionClient,
        InMemoryChatHistoryProvider provider,
        string? systemPrompt,
        IReadOnlyList<AIFunction> functions)
    {
        IChatClient agentClient = executionClient
            .AsBuilder()
            .UseFunctionInvocation(NullLoggerFactory.Instance, options =>
            {
                options.MaximumIterationsPerRequest = int.MaxValue;
                options.MaximumConsecutiveErrorsPerRequest = 1;
                options.AllowConcurrentInvocation = false;
                options.TerminateOnUnknownCalls = false;
            })
            .UsePerServiceCallChatHistoryPersistence()
            .Build();

        return new ChatClientAgent(
            agentClient,
            new ChatClientAgentOptions
            {
                Name = "KuroeLlm",
                ChatOptions = new ChatOptions
                {
                    Tools = [.. functions],
                    Instructions = systemPrompt,
                },
                ChatHistoryProvider = new RequestPersistingChatHistoryProvider(provider),
                UseProvidedChatClientAsIs = true,
                RequirePerServiceCallChatHistoryPersistence = true,
            },
            NullLoggerFactory.Instance,
            null);
    }

    /// <summary>恢复一次执行的会话。接续历史时把本轮输入追加到恢复后的历史。</summary>
    private static async Task<ErrorOr<IConversation>> RestoreAsync(
        ChatClientAgent agent,
        InMemoryChatHistoryProvider provider,
        ExecutionHistory history,
        IExecutionRequestEntry requests,
        ExecutionChatClient executionClient,
        LlmAgentSessionPayload restored,
        bool continuesRound,
        ToolSet tools,
        IAsyncDisposable? disposal,
        CancellationToken cancellationToken)
    {
        AgentSession session;
        try
        {
            session = await AgentSessionCodec
                .RestoreAsync(agent, restored, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return Error.Failure(LlmErrorCodes.Restore, $"会话恢复失败：{ex.Message}");
        }

        if (!continuesRound)
        {
            List<ChatMessage> messages = provider.GetMessages(session);
            history.LayOut(messages);
            provider.SetMessages(session, messages);
        }

        return new Session(
            agent,
            session,
            provider,
            history,
            requests,
            executionClient,
            restored: continuesRound,
            tools,
            disposal);
    }

    /// <summary>释放缓存的模型客户端。</summary>
    public void Dispose() => _clients.Dispose();
}