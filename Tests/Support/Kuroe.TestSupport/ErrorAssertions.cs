using ErrorOr;
using Xunit;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.TestSupport;

/// <summary>错误的结构化定位：作用域、流程名与节点定位，取自错误元数据。
/// 定位只列流程名与节点在流程里的路径，不承载说明文本。</summary>
public readonly record struct ErrorLocation(string Scope, string? Flow, string? Node)
{
    /// <summary>节点库定义的作用域与节点定位。</summary>
    public static ErrorLocation LibraryNode(string node) => new("library", null, node);

    /// <summary>一条流程的节点定位。</summary>
    public static ErrorLocation FlowNode(string flow, string node) => new("flow", flow, node);

    /// <summary>一条流程整体的定位，没有节点。</summary>
    public static ErrorLocation FlowBody(string flow) => new("flow", flow, null);

    /// <summary>按错误元数据取出定位，缺项为空。</summary>
    public static ErrorLocation Of(Error error) =>
        new(
            error.Metadata?.GetValueOrDefault("scope")?.ToString() ?? string.Empty,
            error.Metadata?.GetValueOrDefault("flow")?.ToString(),
            error.Metadata?.GetValueOrDefault("node")?.ToString());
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
}

/// <summary>错误断言：错误码与结构化定位是判定依据，错误说明只用于展示断言。</summary>
/// <remarks>判定断言取 AssertErrorCode、AssertErrorCodeAt、AssertErrorsAt、AssertErrorsContainCode、
/// AssertErrorsContainAt；展示断言取 AssertErrorShown、AssertErrorsShownContain、AssertErrorShownContains。
/// 完整核对一条预期错误时用 ExpectedError 配对断言，说明全文与判定分开为两次断言，失败信息能区分判错还是展示变了。</remarks>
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

    /// <summary>断言结果出错，错误集合里存在给定错误码与结构化定位的判定。</summary>
    public static void AssertErrorsContainAt<T>(this ErrorOr<T> result, string code, ErrorLocation location)
    {
        Assert.True(result.IsError, $"应当出错并给出错误码 {code}。");
        AssertErrorsContainAt(result.ErrorsOrEmptyList, code, location);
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

    /// <summary>断言错误集合里有一条给定预期错误：判定取错误码与结构化定位，说明全文只核对已判定子集里的展示。</summary>
    public static void AssertErrorsContainAt(IReadOnlyList<Error> errors, ExpectedError expected)
    {
        Error[] located =
        [
            .. errors.Where(error =>
                error.Code == expected.Code && ErrorLocation.Of(error) == expected.Location),
        ];
        Assert.NotEmpty(located);
        Assert.Contains(located, error => error.Description == expected.Description);
    }

    /// <summary>断言错误集合里有一条符合给定错误码与结构化定位的判定。</summary>
    public static void AssertErrorsContainAt(IReadOnlyList<Error> errors, string code, ErrorLocation location) =>
        Assert.Contains(errors, error => error.Code == code && ErrorLocation.Of(error) == location);

    /// <summary>断言错误集合里存在给定错误码。判定只用错误码。</summary>
    public static void AssertErrorsContainCode(IReadOnlyList<Error> errors, string code) =>
        Assert.Contains(errors, error => error.Code == code);

    /// <summary>展示断言：错误说明全文对应给定文本。只核对展示，不参与判定。</summary>
    public static void AssertErrorShown(Error error, string description) =>
        Assert.Equal(description, error.Description);

    /// <summary>展示断言：错误说明全文逐条对应给定文本。只核对展示，不参与判定。</summary>
    public static void AssertErrorShown(IReadOnlyList<Error> errors, params string[] descriptions) =>
        Assert.Equal(descriptions, errors.Select(error => error.Description));

    /// <summary>展示断言：错误集合里有一条错误码为给定码，说明包含给定片段。判定取错误码，片段只核对展示。</summary>
    public static void AssertErrorsShownContain(IReadOnlyList<Error> errors, string code, string text)
    {
        AssertErrorsContainCode(errors, code);
        Assert.Contains(errors, error => error.Description.Contains(text, StringComparison.Ordinal));
    }

    /// <summary>展示断言：结果第一条错误说明包含给定片段。只核对展示，不参与判定。</summary>
    public static void AssertErrorShownContains<T>(this ErrorOr<T> result, string text) =>
        Assert.Contains(text, result.FirstError.Description, StringComparison.Ordinal);
}
