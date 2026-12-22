using ErrorOr;
using Kuroe.FlowDescription.Compilation.Contract;
using Kuroe.FlowDescription.Description.Contract;
using Kuroe.FlowDescription.Semantics.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.FlowIntegration.Library;

/// <summary>流程描述集合的语言校验：整体成功直接用结果，整体失败时逐条流程校验，把失败隔离在单条流程。</summary>
internal static class FlowDescriptionValidation
{
    /// <summary>一次语言校验的结果：可用流程名与不可用流程。</summary>
    internal sealed record Result(
        IReadOnlyList<FlowName> Available,
        IReadOnlyList<FlowFailure> Failures);

    /// <summary>校验一份流程描述集合。</summary>
    internal static ErrorOr<Result> Validate(FlowDescriptionSet document, IFlowSemanticCompiler compiler)
    {
        ErrorOr<IReadOnlyList<FlowSemantics>> whole = compiler.CompileWithSemantics(document);
        if (!whole.IsError)
        {
            return new Result([.. whole.Value.Select(semantics => semantics.Definition.Name)], []);
        }

        if (document.Flows.Count == 0)
        {
            return whole.ErrorsOrEmptyList;
        }

        List<FlowName> available = [];
        List<FlowFailure> failures = [];
        foreach (FlowEntry flow in document.Flows)
        {
            ErrorOr<IReadOnlyList<FlowSemantics>> single = compiler.CompileWithSemantics(
                new FlowDescriptionSet(document.Nodes, [flow]));
            if (single.IsError)
            {
                ErrorOr<FlowName> parsed = FlowName.Create(flow.Name);
                FlowName name = parsed.IsError ? new FlowName(flow.Name) : parsed.Value;

                failures.Add(new FlowFailure(name, single.ErrorsOrEmptyList));
            }
            else
            {
                available.Add(single.Value[0].Definition.Name);
            }
        }

        return new Result(available, failures);
    }
}
