using Kuroe.FlowDescription.Compilation.Contract.NodeTypes;

namespace Kuroe.Host.Ability.Node.Container;

/// <summary>图流程内置容器描述的注册入口。</summary>
public static class ContainerNodeTypeDescriptions
{
    /// <summary>把容器的描述注册进注册表。</summary>
    public static void RegisterInto(INodeTypeDescriptionRegistry files) => files.Register(new ContainerNodeTypeDescription());
}