using ErrorOr;
using Xunit;
using Kuroe.FlowDescription.Description.Contract.Reporting;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.TestSupport;

/// <summary>错误的结构化定位：作用域与作用域内的标识，取自错误元数据。
/// 定位只列标识，不承载说明文本。</summary>
public readonly record struct ErrorLocation(string Scope, string? Flow, string? Node, string? Port, string? Tool)
{
    /// <summary>节点库定义作用域的节点定位。</summary>
    public static ErrorLocation LibraryNode(string node) => new(NodeScope.LibraryScope, null, node, null, null);

    /// <summary>流程作用域的节点定位。</summary>
    public static ErrorLocation FlowNode(string flow, string node) => new(NodeScope.FlowScope, flow, node, null, null);

    /// <summary>流程作用域的整体定位，没有节点。</summary>
    public static ErrorLocation FlowBody(string flow) => new(NodeScope.FlowScope, flow, null, null, null);

    /// <summary>开始输入作用域的开始端口定位。</summary>
    public static ErrorLocation TaskInputPort(string port) => new(FlowErrors.TaskInputScope, null, null, port, null);

    /// <summary>宿主开始输入表作用域的端口定位。</summary>
    public static ErrorLocation HostInputPort(string flow, string port) => new("host-input", flow, null, port, null);

    /// <summary>宿主开始输入表作用域的流程定位，没有端口。</summary>
    public static ErrorLocation HostInputFlow(string flow) => new("host-input", flow, null, null, null);

    /// <summary>宿主开始输入表作用域的表级定位，没有流程与端口。</summary>
    public static ErrorLocation HostInputFile() => new("host-input", null, null, null, null);

    /// <summary>跨文件冲突作用域的流程名定位。</summary>
    public static ErrorLocation ConflictFlow(string flow) => new("file-conflict", flow, null, null, null);

    /// <summary>跨文件冲突作用域的节点名定位。</summary>
    public static ErrorLocation ConflictNode(string node) => new("file-conflict", null, node, null, null);

    /// <summary>命令工具作用域的工具定位。</summary>
    public static ErrorLocation CommandTool(string tool) => new("command-tool", null, null, null, tool);

    /// <summary>按错误元数据取出定位，缺项为空。</summary>
    public static ErrorLocation Of(Error error) =>
        new(
            error.Metadata?.GetValueOrDefault(FlowErrors.ScopeKey)?.ToString() ?? string.Empty,
            error.Metadata?.GetValueOrDefault(FlowErrors.FlowKey)?.ToString(),
            error.Metadata?.GetValueOrDefault(NodeScope.NodeKey)?.ToString(),
            error.Metadata?.GetValueOrDefault(FlowErrors.PortKey)?.ToString(),
            error.Metadata?.GetValueOrDefault("tool")?.ToString());
}

/// <summary>一条预期错误：判定取错误码与结构化定位，说明全文只作展示断言。</summary>
public readonly record struct ExpectedError(string Code, ErrorLocation Location, string Description)
{
    /// <summary>节点库定义作用域的一条预期错误，错误码是节点条目错误。</summary>
    public static ExpectedError Library(string node, string description) =>
        new(FlowErrorCodes.FlowEntry, ErrorLocation.LibraryNode(node), $"节点库定义 {node}：{description}");

    /// <summary>一条流程的节点预期错误，错误码是节点条目错误。</summary>
    public static ExpectedError Node(string flow, string node, string description) =>
        new(FlowErrorCodes.FlowEntry, ErrorLocation.FlowNode(flow, node), $"流程 {flow} 的节点 {node}：{description}");

    /// <summary>一条流程整体的预期错误，错误码是流程组合错误。</summary>
    public static ExpectedError Body(string flow, string description) =>
        new(FlowErrorCodes.FlowComposition, ErrorLocation.FlowBody(flow), $"流程 {flow}：{description}");

    /// <summary>开始输入的一条预期错误，按开始端口定位。</summary>
    public static ExpectedError TaskInput(string port, string description) =>
        new(FlowErrorCodes.TaskInput, ErrorLocation.TaskInputPort(port), description);
}

/// <summary>错误断言：错误码与结构化定位是判定依据，错误说明只用于展示断言。</summary>
/// <remarks>判定断言取 AssertErrorCode、AssertErrorCodeAt、AssertErrorsAt、AssertErrorsContainCode、
/// AssertErrorsContainAt；展示断言取 AssertErrorShown、AssertErrorShownContains。
/// 完整核对一条预期错误时用 ExpectedError 配对断言，说明全文与判定分开为两次断言，失败信息能区分判错还是展示变了。
/// 码、定位与说明片段一起核对的场景用 AssertErrorsContainAtShown，片段只在已配对的那条错误上作展示断言。</remarks>
public static class ErrorAssertions
{
    /// <summary>断言结果出错，错误码为给定码。判定只用错误码。</summary>
    public static void AssertErrorCode<T>(this ErrorOr<T> result, string code)
    {
        Assert.True(result.IsError, $"应当出错并给出错误码 {code}。");
        Assert.Equal(code, result.FirstError.Code);
    }

    /// <summary>断言结果出错，错误码为给定码。判定只用错误码。</summary>
    public static void AssertErrorCode(this ErrorOr<Success> result, string code)
    {
        Assert.True(result.IsError, $"应当出错并给出错误码 {code}。");
        Assert.Equal(code, result.FirstError.Code);
    }

    /// <summary>断言结果出错，判定取错误码与结构化定位。</summary>
    public static void AssertErrorCodeAt<T>(this ErrorOr<T> result, string code, ErrorLocation location)
    {
        Assert.True(result.IsError, $"应当出错并给出错误码 {code}。");
        Assert.Equal(code, result.FirstError.Code);
        Assert.Equal(location, ErrorLocation.Of(result.FirstError));
    }

    /// <summary>断言结果出错，判定取错误码与结构化定位。</summary>
    public static void AssertErrorCodeAt(this ErrorOr<Success> result, string code, ErrorLocation location)
    {
        Assert.True(result.IsError, $"应当出错并给出错误码 {code}。");
        Assert.Equal(code, result.FirstError.Code);
        Assert.Equal(location, ErrorLocation.Of(result.FirstError));
    }

    /// <summary>断言结果出错，判定错误码为给定码，说明全文作展示断言。</summary>
    public static void AssertError<T>(this ErrorOr<T> result, string code, string description)
    {
        result.AssertErrorCode(code);
        AssertErrorShown(result.FirstError, description);
    }

    /// <summary>断言结果出错，判定错误码为给定码，说明全文作展示断言。</summary>
    public static void AssertError(this ErrorOr<Success> result, string code, string description)
    {
        result.AssertErrorCode(code);
        AssertErrorShown(result.FirstError, description);
    }

    /// <summary>断言结果出错，错误集合里存在给定错误码。判定只用错误码。</summary>
    public static void AssertErrorsContainCode<T>(this ErrorOr<T> result, string code)
    {
        Assert.True(result.IsError, $"应当出错并给出错误码 {code}。");
        Assert.Contains(result.ErrorsOrEmptyList, error => error.Code == code);
    }

    /// <summary>断言结果出错，错误集合里存在给定错误码。判定只用错误码。</summary>
    public static void AssertErrorsContainCode(this ErrorOr<Success> result, string code)
    {
        Assert.True(result.IsError, $"应当出错并给出错误码 {code}。");
        Assert.Contains(result.ErrorsOrEmptyList, error => error.Code == code);
    }

    /// <summary>断言结果出错，错误集合里存在给定错误码与结构化定位的配对。</summary>
    public static void AssertErrorsContainAt<T>(this ErrorOr<T> result, string code, ErrorLocation location)
    {
        Assert.True(result.IsError, $"应当出错并给出错误码 {code}。");
        AssertErrorsContainAt(result.ErrorsOrEmptyList, code, location);
    }

    /// <summary>断言结果出错，且错误集合里有一条给定预期错误：判定取错误码与结构化定位，说明全文作展示断言。</summary>
    public static void AssertErrorsContain<T>(this ErrorOr<T> result, ExpectedError expected)
    {
        Assert.True(result.IsError, $"应当出错并给出错误码 {expected.Code}。");
        AssertErrorsContainAt(result.ErrorsOrEmptyList, expected);
    }

    /// <summary>断言错误集合逐条对应预期错误：判定取错误码与结构化定位，说明全文作展示断言。</summary>
    public static void AssertErrors(IReadOnlyList<Error> errors, params ExpectedError[] expected) =>
        AssertErrorsAt(errors, expected);

    /// <summary>断言错误集合里有一条给定预期错误：判定取错误码与结构化定位，说明全文作展示断言。</summary>
    public static void AssertErrorsContain(IReadOnlyList<Error> errors, ExpectedError expected) =>
        AssertErrorsContainAt(errors, expected);

    /// <summary>断言错误集合逐条对应预期错误：判定取错误码与结构化定位，说明全文只作展示断言。</summary>
    public static void AssertErrorsAt(IReadOnlyList<Error> errors, params ExpectedError[] expected)
    {
        Assert.Equal(
            [.. expected.Select(error => (error.Code, error.Location))],
            errors.Select(error => (error.Code, ErrorLocation.Of(error))));
        AssertErrorShown(errors, [.. expected.Select(error => error.Description)]);
    }

    /// <summary>断言错误集合里有一条给定预期错误：判定取错误码与结构化定位的配对，说明全文只核对已配对子集里的展示。</summary>
    public static void AssertErrorsContainAt(IReadOnlyList<Error> errors, ExpectedError expected)
    {
        Error[] located = Located(errors, expected.Code, expected.Location);
        Assert.NotEmpty(located);
        Assert.Contains(located, error => error.Description == expected.Description);
    }

    /// <summary>断言错误集合里有一条符合给定错误码与结构化定位的配对。</summary>
    public static void AssertErrorsContainAt(IReadOnlyList<Error> errors, string code, ErrorLocation location) =>
        Assert.Contains(errors, error => error.Code == code && ErrorLocation.Of(error) == location);

    /// <summary>断言错误集合里有符合给定错误码与结构化定位的配对，且其中一条的说明包含给定片段。判定取码与定位，片段只作展示断言。</summary>
    public static void AssertErrorsContainAtShown(
        IReadOnlyList<Error> errors,
        string code,
        ErrorLocation location,
        string text)
    {
        Error[] located = Located(errors, code, location);
        Assert.NotEmpty(located);
        Assert.Contains(located, error => error.Description.Contains(text, StringComparison.Ordinal));
    }

    /// <summary>断言错误集合里存在给定错误码。判定只用错误码。</summary>
    public static void AssertErrorsContainCode(IReadOnlyList<Error> errors, string code) =>
        Assert.Contains(errors, error => error.Code == code);

    /// <summary>展示断言：错误说明全文对应给定文本。只核对展示，不参与判定。</summary>
    public static void AssertErrorShown(Error error, string description) =>
        Assert.Equal(description, error.Description);

    /// <summary>展示断言：错误说明全文逐条对应给定文本。只核对展示，不参与判定。</summary>
    public static void AssertErrorShown(IReadOnlyList<Error> errors, params string[] descriptions) =>
        Assert.Equal(descriptions, errors.Select(error => error.Description));

    /// <summary>展示断言：结果第一条错误说明包含给定片段。只核对展示，不参与判定。</summary>
    public static void AssertErrorShownContains<T>(this ErrorOr<T> result, string text) =>
        Assert.Contains(text, result.FirstError.Description, StringComparison.Ordinal);

    private static Error[] Located(IReadOnlyList<Error> errors, string code, ErrorLocation location) =>
        [.. errors.Where(error => error.Code == code && ErrorLocation.Of(error) == location)];
}
