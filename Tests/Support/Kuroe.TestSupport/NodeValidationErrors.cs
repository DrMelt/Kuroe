using ErrorOr;
using Kuroe.FlowDescription.Description.Contract.Reporting;

namespace Kuroe.TestSupport;

/// <summary>节点校验的错误收集：把校验文本经节点作用域组装成带错误码与结构化定位的错误，供预期错误配对判定。
/// 作用域取流程或节点库，节点标识取作用域内的节点标签。</summary>
public sealed class NodeValidationErrors
{
    private readonly string _node;
    private readonly List<Error> _errors = [];

    private NodeValidationErrors(NodeScope scope, string node)
    {
        Scope = scope;
        _node = node;
    }

    /// <summary>节点校验的作用域，供按作用域组装错误的校验规则直接取用。</summary>
    public NodeScope Scope { get; }

    /// <summary>按报出顺序收集到的错误。</summary>
    public IReadOnlyList<Error> Errors => _errors;

    /// <summary>一条流程作用域下的节点校验收集：文本经流程作用域的节点组装成错误。</summary>
    /// <param name="flow">流程名。</param>
    /// <param name="node">作用域内的节点标识。</param>
    public static NodeValidationErrors Flow(string flow, string node) =>
        new(NodeScope.Flow(flow), node);

    /// <summary>节点库定义作用域的节点校验收集：文本经节点库作用域的节点组装成错误。</summary>
    /// <param name="node">作用域内的节点标识。</param>
    public static NodeValidationErrors Library(string node) =>
        new(NodeScope.Library, node);

    /// <summary>校验文本出口：把校验文本经作用域组装成带错误码与结构化定位的错误。</summary>
    public void Fail(string message) => _errors.Add(Scope.Node(_node, message));

    /// <summary>校验错误出口：收集已带定位的错误。</summary>
    public void Add(Error error) => _errors.Add(error);
}
