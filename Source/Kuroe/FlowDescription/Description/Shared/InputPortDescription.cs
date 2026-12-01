namespace Kuroe.FlowDescription.Description.Shared;

/// <summary>输入端口条目：执行节点与容器共用。Type 是已注册的端口类型名。
/// 值由 <see cref="NodeDescription.Bindings"/> 或 <see cref="NodeDescription.From"/> 提供。Role 是执行角色。
/// Mode 只为兼容旧文件保留，读取时转换为 Role 与容器 Forwarding，新文件不应写。</summary>
public sealed record InputPortDescription(
    string Name,
    string? Type = null,
    string? Description = null,
    string? Default = null,
    InputRoleDescription? Role = null,
    PortModeDescription? Mode = null);