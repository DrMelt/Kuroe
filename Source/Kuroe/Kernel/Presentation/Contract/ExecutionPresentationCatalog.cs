using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>执行表现目录：按执行器身份登记执行表现提供者。
/// 登记重复身份在登记时报错，启动期校验所需身份都有提供者，运行期按身份取提供者读取执行数据中的载荷，解码失败返回错误。</summary>
public sealed class ExecutionPresentationCatalog
{
    private readonly List<IExecutionPresentationProvider> _providers = [];
    private readonly Dictionary<ExecutorIdentity, IExecutionPresentationProvider> _byExecutor = [];

    /// <summary>按登记顺序给出的提供者。</summary>
    public IReadOnlyList<IExecutionPresentationProvider> Providers => _providers;

    /// <summary>登记一个提供者。身份已登记时拒绝并返回错误，未登记时登记并返回成功。</summary>
    public ErrorOr<Success> Register(IExecutionPresentationProvider provider)
    {
        if (_byExecutor.ContainsKey(provider.Executor))
        {
            return Error.Validation(
                PresentationErrorCodes.Provider,
                $"执行器 {provider.Executor} 已登记执行表现提供者。");
        }

        _providers.Add(provider);
        _byExecutor[provider.Executor] = provider;

        return Result.Success;
    }

    /// <summary>启动期校验：每一个需要的执行器身份都有提供者，缺少时一次给出全部缺失身份。</summary>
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
                PresentationErrorCodes.Provider,
                $"执行器 {string.Join('、', missing.Select(executor => executor.Value))} 没有执行表现提供者。");
    }

    /// <summary>按快照上的执行器身份取提供者并解码简短摘要。身份没有提供者或摘要不可解码时返回错误，没有摘要时为空。</summary>
    public ErrorOr<FlowPresentationSection?> Summary(ExecutionSnapshot snapshot)
    {
        if (!_byExecutor.TryGetValue(snapshot.Request.Executor, out IExecutionPresentationProvider? provider))
        {
            return Error.Validation(
                PresentationErrorCodes.Provider,
                $"执行器 {snapshot.Request.Executor} 没有执行表现提供者。");
        }

        try
        {
            return provider.Summary(snapshot);
        }
        catch (Exception exception)
        {
            return Error.Failure(
                PresentationErrorCodes.Data,
                $"执行器 {snapshot.Request.Executor} 的摘要无法给出：{exception.Message}");
        }
    }

    /// <summary>按快照上的执行器身份取提供者并解码表现段。身份没有提供者或载荷不可解码时返回错误，不退化为空表现。</summary>
    public ErrorOr<FlowPresentationSection> Section(ExecutionSnapshot snapshot)
    {
        if (!_byExecutor.TryGetValue(snapshot.Request.Executor, out IExecutionPresentationProvider? provider))
        {
            return Error.Validation(
                PresentationErrorCodes.Provider,
                $"执行器 {snapshot.Request.Executor} 没有执行表现提供者。");
        }

        try
        {
            return provider.Section(snapshot);
        }
        catch (Exception exception)
        {
            return Error.Failure(
                PresentationErrorCodes.Report,
                $"执行器 {snapshot.Request.Executor} 的表现段无法给出：{exception.Message}");
        }
    }
}