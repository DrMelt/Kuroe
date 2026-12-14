using ErrorOr;
using Kuroe.Flow.Compilation;
using Kuroe.Flow.Graph.Contract.StaticGraph;
using Kuroe.FlowDescription.Compilation.Library;
using Kuroe.FlowDescription.Description.Contract;
using Kuroe.FlowDescription.Compilation.Contract;
using Kuroe.FlowDescription.Compilation.Contract.NodeTypes;
using Kuroe.FlowDescription.Definition.Contract.Flow;
using Kuroe.FlowDescription.Semantics;
using Kuroe.FlowDescription.Semantics.Contract;
using Kuroe.TestSupport;

namespace Kuroe.FlowDescription.Compilation.Integration.Tests;

/// <summary>测试用的描述编译加图编译组合。</summary>
internal static class GraphCompilerTestHelper
{
    /// <summary>按类型注册表编译文档并建立图执行视图。</summary>
    public static ErrorOr<IReadOnlyList<FlowGraph>> Compile(
        INodeTypeDescriptionRegistry types,
        FlowDescriptionSet document,
        bool ensureFromInputs = true)
    {
        IFlowSemanticsAnalyzer semantics = new FlowSemanticsAnalyzer();
        IFlowDescriptionCompiler descriptions = new FlowDescriptionCompiler(types, new NodeLibraryExpander(), semantics);
        FlowDescriptionSet prepared = LlmTestDefaults.Apply(document);
        if (ensureFromInputs)
        {
            prepared = FlowTestDefaults.EnsureFromInputs(prepared);
        }

        ErrorOr<IReadOnlyList<FlowDefinition>> expanded = descriptions.Compile(prepared);
        if (expanded.IsError)
        {
            return expanded.ErrorsOrEmptyList;
        }

        FlowGraphCompiler graphs = new(semantics);
        List<FlowGraph> flows = [];
        List<Error> errors = [];
        foreach (FlowDefinition flow in expanded.Value)
        {
            ErrorOr<FlowGraph> compiled = graphs.Compile(flow);
            if (compiled.IsError)
            {
                errors.AddRange(compiled.ErrorsOrEmptyList);
                continue;
            }

            flows.Add(compiled.Value);
        }

        return errors.Count > 0 ? errors : flows;
    }
}
