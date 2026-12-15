using ErrorOr;
using Kuroe.Flow.Catalog.Contract;
using Kuroe.Flow.Compilation;
using Kuroe.Flow.Graph.Contract.StaticGraph;
using Kuroe.FlowDescription.Definition.Contract.Flow;
using Kuroe.FlowDescription.Description.Contract;
using Kuroe.Host.FlowIntegration.Library;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.FlowIntegration.GraphFlow;

/// <summary>图流程目录的只读查询：按当前共享流程文档编译图流程，按流程隔离失败。</summary>
public sealed class GraphFlowCatalog(IFlowLibrary library, IFlowCompiler compiler)
    : IFlowCatalog, IFlowRuntimeCatalog, IFlowImplementationFailures
{
    private readonly Lock _gate = new();
    private FlowDescriptionSet? _document;
    private IReadOnlyList<FlowGraph> _compiled = [];
    private IReadOnlyList<FlowFailure> _failures = [];
    private IReadOnlyList<Error> _documentErrors = [];

    /// <summary>整份文档的编译错误：文档无法进入逐流程编译时给出原因。</summary>
    public IReadOnlyList<Error> DocumentErrors
    {
        get
        {
            lock (_gate)
            {
                EnsureCurrent();
                return _documentErrors;
            }
        }
    }

    /// <summary>不可用流程：流程名与图流程编译错误，按流程顺序。</summary>
    public IReadOnlyList<FlowFailure> Failures
    {
        get
        {
            lock (_gate)
            {
                EnsureCurrent();
                return _failures;
            }
        }
    }

    /// <summary>全部流程，按文件顺序。</summary>
    public IReadOnlyList<FlowDefinition> All()
    {
        lock (_gate)
        {
            EnsureCurrent();
            return [.. _compiled.Select(flow => flow.Definition)];
        }
    }

    /// <summary>按名取展开后的流程，不存在时返回错误。</summary>
    public ErrorOr<FlowDefinition> Find(FlowName name)
    {
        ErrorOr<FlowGraph> flow = FindCompiled(name);

        return flow.IsError ? flow.ErrorsOrEmptyList : flow.Value.Definition;
    }

    /// <summary>按名取编译完成的流程，不存在时返回错误。</summary>
    public ErrorOr<FlowGraph> FindCompiled(FlowName name)
    {
        lock (_gate)
        {
            EnsureCurrent();
            if (_documentErrors.Count > 0)
            {
                return [.. _documentErrors];
            }

            FlowGraph? flow = _compiled.FirstOrDefault(candidate => candidate.Definition.Name == name);
            if (flow is not null)
            {
                return flow;
            }

            FlowFailure? failure = _failures.FirstOrDefault(candidate => candidate.Name == name);

            return failure is null ? [FlowErrors.FlowNotFound(name.Value)] : [.. failure.Errors];
        }
    }

    private void EnsureCurrent()
    {
        FlowDescriptionSet current = library.Document;
        if (ReferenceEquals(_document, current))
        {
            return;
        }

        ErrorOr<FlowSetCompilation.CompileResult> compiled =
            FlowSetCompilation.Compile(current, compiler);
        _document = current;
        _compiled = compiled.IsSuccess ? compiled.Value.Flows : [];
        _failures = compiled.IsSuccess ? compiled.Value.Failures : [];
        _documentErrors = compiled.IsSuccess ? [] : [.. compiled.ErrorsOrEmptyList];
    }
}
