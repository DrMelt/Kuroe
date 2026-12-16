using ErrorOr;

namespace Kuroe.Kernel.TaskModel.Contract;

/// <summary>流程与流程装配的错误构造。</summary>
public static class FlowErrors
{
    /// <summary>错误元数据里的作用域键。</summary>
    public const string ScopeKey = "scope";

    /// <summary>错误元数据里的流程名键：流程整体错误按流程名定位。</summary>
    public const string FlowKey = "flow";

    /// <summary>流程作用域在元数据里的取值。</summary>
    public const string FlowScope = "flow";

    /// <summary>一条流程整体的错误，带流程作用域与流程名元数据。</summary>
    public static Error Body(string flow, string message) =>
        Error.Validation(
            FlowErrorCodes.FlowComposition,
            $"流程 {flow}：{message}",
            new Dictionary<string, object> { [ScopeKey] = FlowScope, [FlowKey] = flow });

    /// <summary>没有该名称的流程模板。</summary>
    public static Error FlowNotFound(string name) =>
        Error.NotFound(FlowErrorCodes.FlowNotFound, $"没有名为 {name} 的流程。");
}
