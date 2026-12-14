namespace Kuroe.FlowDescription.Description.Contract;

/// <summary>容器发布配置的描述：输出端口到子树成员端口的映射，以及可选的发布触发端口。</summary>
/// <param name="Trigger">发布触发来源，写 成员@端口；未给出时由输出来源驱动发布。</param>
/// <param name="Sources">输出端口名到子树成员端口的映射。</param>
public sealed record PublishDescription(
    string? Trigger = null,
    IReadOnlyDictionary<string, string>? Sources = null);