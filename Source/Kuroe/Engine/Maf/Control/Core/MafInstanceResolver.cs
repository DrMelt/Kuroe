using Kuroe.Maf.Definition;

namespace Kuroe.Maf.Control;

/// <summary>按实例边界与消息确定节点所属实例。</summary>
internal static class MafInstanceResolver
{
    /// <summary>步骤所属实例：回到父容器实例，根级步骤属于根实例。</summary>
    internal static MafInstanceId ResolveStep(MafInstanceBoundary? boundary, MafStepMessage message)
    {
        if (boundary is null || boundary.Root)
        {
            return MafInstanceId.Root;
        }

        if (message.Instance.Container == boundary.ParentContainer)
        {
            return message.Instance;
        }

        PublicationRevision version = GateVersion(boundary, message) ?? PublicationRevision.None;
        return boundary.ParentIsRoot
            ? message.Instance
            : message.Instance.Child(boundary.ParentContainer, version);
    }

    /// <summary>容器所属实例：父实例下的容器实例，门控新版本建立新实例。</summary>
    internal static MafInstanceId ResolveContainer(MafInstanceBoundary? boundary, MafStepMessage message)
    {
        if (boundary is null)
        {
            return MafInstanceId.Root;
        }

        if (message.Instance.Container == boundary.Container)
        {
            return message.Instance;
        }

        PublicationRevision version = GateVersion(boundary, message) ?? PublicationRevision.None;
        MafInstanceId parent = boundary.ParentIsRoot
            ? message.Instance
            : message.Instance.Child(boundary.ParentContainer, version);
        return parent.Child(boundary.Container, version);
    }

    private static PublicationRevision? GateVersion(MafInstanceBoundary boundary, MafStepMessage message)
    {
        if (boundary.GateSource is not { } source || boundary.GatePort is not { } port)
        {
            return null;
        }

        MafStepOutput? output = message.Outputs.FirstOrDefault(item =>
            item.Step == source && item.Port == port);
        return output is { } value && value.Revision > PublicationRevision.None ? value.Revision : null;
    }
}