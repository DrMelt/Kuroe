using Kuroe.Flow.Catalog.Contract;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Flow.Record.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Flow.Control.Runtime.Engine;

/// <summary>图流程的身份：流程种类、实现标识与流程归属。</summary>
public sealed class GraphFlowIdentity(IFlowRuntimeCatalog flows) : IFlowIdentity
{
    /// <summary>图流程的实现标识。</summary>
    public const string Implementation = "graph";

    /// <inheritdoc/>
    string IFlowIdentity.Implementation => Implementation;

    /// <inheritdoc/>
    public string DisplayName => "图流程";

    /// <inheritdoc/>
    public bool Claims(FlowName name) => flows.FindCompiled(name).IsSuccess;

    /// <inheritdoc/>
    public bool Claims(FlowIdentity identity) =>
        identity.Kind == GraphFlowKind.Value && identity.Implementation == Implementation;
}