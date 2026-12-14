namespace Kuroe.FlowDescription.Json.FileSystem;

/// <summary>容器发布配置的文件形状：可选发布触发来源与输出来源映射。</summary>
public sealed class PublishDto
{
    /// <summary>发布触发来源，写 成员@端口。</summary>
    public string? Trigger { get; set; }

    /// <summary>输出端口名到子树成员端口的映射。</summary>
    public Dictionary<string, string>? Sources { get; set; }
}