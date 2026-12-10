using Kuroe.Host.Ability.Tool.Json;

namespace Kuroe.Host.Ability.Tool.Implementation.Command.Json;

/// <summary>命令工具配置格式的注册入口。</summary>
public static class CommandToolConfigs
{
    /// <summary>把命令工具的配置格式注册进注册表。</summary>
    public static void RegisterInto(ToolConfigFormats formats) => formats.Register(new CommandToolConfigFormat());
}