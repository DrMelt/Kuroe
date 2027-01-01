using ErrorOr;
using Kuroe.Host.Ability.Forgejo.Configuration;
using Kuroe.Host.Ability.Tool.Json;

namespace Kuroe.Host.Ability.Tool.Implementation.Forgejo;

/// <summary>Forgejo 配置格式的解释：把 forgejo.json 解释成 Forgejo 配置段，不产出配置工具。</summary>
public sealed class ForgejoConfigFormat : IToolConfigFormat
{
    /// <summary>本格式的标识，配置目录下同名的文件承载该格式。</summary>
    public string Id => "forgejo.json";

    /// <summary>解释一份 Forgejo 配置，得到 Forgejo 配置段。</summary>
    public ErrorOr<ToolConfigContent> Read(ToolConfigDocument document, ToolConfigContext context)
    {
        ErrorOr<ForgejoAppConfig> app = ForgejoConfigs.Parse(document.Text, document.Source);
        if (app.IsError)
        {
            return app.ErrorsOrEmptyList;
        }

        return new ToolConfigContent([], [new ForgejoConfigSection(app.Value)]);
    }
}

/// <summary>Forgejo 配置格式的注册入口。</summary>
public static class ForgejoToolConfigs
{
    /// <summary>把 Forgejo 配置格式注册进注册表。</summary>
    public static void RegisterInto(ToolConfigFormats formats) => formats.Register(new ForgejoConfigFormat());
}
