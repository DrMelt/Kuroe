using Kuroe.Kernel.Control.Contract;
using Kuroe.Maf.Definition;
using Kuroe.Maf.Record.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Maf.Control;

/// <summary>MAF 流程的身份：流程种类、实现标识与流程归属。</summary>
public sealed class MafFlowIdentity(IMafFlowSource flows) : IFlowIdentity
{
    /// <summary>MAF 流程的实现标识。</summary>
    public const string Implementation = "maf";

    /// <inheritdoc/>
    string IFlowIdentity.Implementation => Implementation;

    /// <inheritdoc/>
    public string DisplayName => "MAF 流程";

    /// <inheritdoc/>
    public bool Claims(FlowName name) => flows.Find(name).IsSuccess;

    /// <inheritdoc/>
    public bool Claims(FlowIdentity identity) =>
        identity.Kind == MafFlowKind.Value && identity.Implementation == Implementation;
}