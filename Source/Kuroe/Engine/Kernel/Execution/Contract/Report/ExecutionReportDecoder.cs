using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Kernel.Execution.Contract.Report;

/// <summary>执行报告的解码器：一种执行器身份对应一个解码器，把执行器负载解码为中性数据。
/// 解码只产出领域字段与文本，不产出页面结构、文案与色调。</summary>
public interface IExecutionReportDecoder
{
    /// <summary>本解码器负责的执行器身份，全目录内唯一。</summary>
    ExecutorIdentity Executor { get; }

    /// <summary>把一次执行快照里的执行器报告解码为中性数据，报告不可解码时返回错误。</summary>
    ErrorOr<ExecutionReportData> Decode(ExecutionSnapshot snapshot);

    /// <summary>给出本执行器的简短摘要，没有摘要时为空。默认没有摘要。</summary>
    ErrorOr<ExecutionReportData?> Summary(ExecutionSnapshot snapshot) => (ExecutionReportData?)null;
}

/// <summary>一次执行报告的解码结果：报告种类、阶段、字段与失败说明。</summary>
/// <param name="Executor">报告的执行器身份。</param>
/// <param name="Kind">报告种类标识，如 llm、command、file.read。</param>
/// <param name="Phase">执行阶段。</param>
/// <param name="Fields">报告字段，按给出顺序。</param>
/// <param name="Detail">失败说明，成功时为空。</param>
public sealed record ExecutionReportData(
    ExecutorIdentity Executor,
    string Kind,
    ExecutionReportPhase Phase,
    IReadOnlyList<ExecutionReportField> Fields,
    string? Detail);

/// <summary>报告里的一个中性字段：键与取值。</summary>
/// <param name="Key">字段键，同一执行器内唯一。</param>
/// <param name="Value">字段取值。</param>
public sealed record ExecutionReportField(string Key, ExecutionReportValue Value);

/// <summary>报告字段的中性取值，取文本、标记、计数、耗时、请求统计或用量统计之一。</summary>
public abstract record ExecutionReportValue
{
    /// <summary>文本取值。</summary>
    /// <param name="Value">文本，未给出时为空。</param>
    public sealed record Text(string? Value) : ExecutionReportValue;

    /// <summary>是否标记。</summary>
    /// <param name="Value">是否成立。</param>
    public sealed record Flag(bool Value) : ExecutionReportValue;

    /// <summary>计数取值。</summary>
    /// <param name="Value">计数，未给出时为空。</param>
    public sealed record Count(long? Value) : ExecutionReportValue;

    /// <summary>耗时取值。</summary>
    /// <param name="Value">耗时，尚未结束时为空。</param>
    public sealed record Elapsed(TimeSpan? Value) : ExecutionReportValue;

    /// <summary>请求次数统计。</summary>
    /// <param name="Total">请求总数。</param>
    /// <param name="WithoutUsage">未返回用量的请求数。</param>
    public sealed record Requests(int Total, int WithoutUsage) : ExecutionReportValue;

    /// <summary>模型用量统计。</summary>
    /// <param name="Input">输入 token 数。</param>
    /// <param name="Output">输出 token 数。</param>
    /// <param name="Total">合计 token 数。</param>
    /// <param name="CachedInput">缓存输入 token 数。</param>
    /// <param name="Reasoning">推理 token 数。</param>
    public sealed record Tokens(
        long? Input,
        long? Output,
        long? Total,
        long? CachedInput,
        long? Reasoning) : ExecutionReportValue;

    /// <summary>上下文 token 数。</summary>
    /// <param name="Value">最近一次请求的上下文 token 数，未取得时为空。</param>
    public sealed record Context(long? Value) : ExecutionReportValue;

    /// <summary>文本列表。</summary>
    /// <param name="Values">文本项。</param>
    public sealed record Texts(IReadOnlyList<string> Values) : ExecutionReportValue;
}

/// <summary>报告解码的失败错误码。</summary>
public static class ExecutionReportErrorCodes
{
    /// <summary>解码器的注册不合法：身份重复或缺少解码器。</summary>
    public const string Provider = "ExecutionReport.Provider";

    /// <summary>执行报告无法解码：报告未记录、执行器身份不符、格式不受支持或负载不可读。</summary>
    public const string Report = "ExecutionReport.Report";

    /// <summary>执行报告解码所需的其他执行数据载荷缺失或不可读。</summary>
    public const string Data = "ExecutionReport.Data";
}

/// <summary>执行报告解码目录：按执行器身份登记解码器，启动期校验所需身份都有解码器，
/// 运行期按身份取解码器解码报告，失败时返回错误而不退化为空数据。</summary>
public sealed class ExecutionReportDecoderCatalog
{
    private readonly List<IExecutionReportDecoder> _decoders = [];
    private readonly Dictionary<ExecutorIdentity, IExecutionReportDecoder> _byExecutor = [];

    /// <summary>按登记顺序给出的解码器。</summary>
    public IReadOnlyList<IExecutionReportDecoder> Decoders => _decoders;

    /// <summary>登记一个解码器。身份已登记时拒绝并返回错误，未登记时登记并返回成功。</summary>
    public ErrorOr<Success> Register(IExecutionReportDecoder decoder)
    {
        if (_byExecutor.ContainsKey(decoder.Executor))
        {
            return Error.Validation(
                ExecutionReportErrorCodes.Provider,
                $"执行器 {decoder.Executor} 已登记执行报告解码器。");
        }

        _decoders.Add(decoder);
        _byExecutor[decoder.Executor] = decoder;

        return Result.Success;
    }

    /// <summary>启动期校验：每一个需要的执行器身份都有解码器，缺少时一次给出全部缺失身份。</summary>
    public ErrorOr<Success> Verify(IEnumerable<ExecutorIdentity> required)
    {
        ExecutorIdentity[] missing =
        [
            .. required
                .Distinct()
                .Where(executor => !_byExecutor.ContainsKey(executor)),
        ];

        return missing.Length == 0
            ? Result.Success
            : Error.Validation(
                ExecutionReportErrorCodes.Provider,
                $"执行器 {string.Join('、', missing.Select(executor => executor.Value))} 没有执行报告解码器。");
    }

    /// <summary>按快照上的执行器身份取解码器并解码报告。身份没有解码器或报告不可解码时返回错误。</summary>
    public ErrorOr<ExecutionReportData> Decode(ExecutionSnapshot snapshot)
    {
        if (!_byExecutor.TryGetValue(snapshot.Request.Executor, out IExecutionReportDecoder? decoder))
        {
            return Error.Validation(
                ExecutionReportErrorCodes.Provider,
                $"执行器 {snapshot.Request.Executor} 没有执行报告解码器。");
        }

        try
        {
            return decoder.Decode(snapshot);
        }
        catch (Exception exception)
        {
            return Error.Failure(
                ExecutionReportErrorCodes.Report,
                $"执行器 {snapshot.Request.Executor} 的执行报告无法解码：{exception.Message}");
        }
    }

    /// <summary>按快照上的执行器身份给出执行器摘要。身份没有解码器或摘要不可解码时返回错误，没有摘要时为空。</summary>
    public ErrorOr<ExecutionReportData?> Summary(ExecutionSnapshot snapshot)
    {
        if (!_byExecutor.TryGetValue(snapshot.Request.Executor, out IExecutionReportDecoder? decoder))
        {
            return Error.Validation(
                ExecutionReportErrorCodes.Provider,
                $"执行器 {snapshot.Request.Executor} 没有执行报告解码器。");
        }

        try
        {
            return decoder.Summary(snapshot);
        }
        catch (Exception exception)
        {
            return Error.Failure(
                ExecutionReportErrorCodes.Data,
                $"执行器 {snapshot.Request.Executor} 的摘要无法给出：{exception.Message}");
        }
    }
}
