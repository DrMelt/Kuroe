using ErrorOr;
using Kuroe.Host.Ability.Gitea.Configuration;
using Kuroe.Host.Ability.Tool.Json;

namespace Kuroe.Host.Ability.Tool.Implementation.Gitea;

/// <summary>Gitea 配置格式的解释：把 gitea.json 解释成 Gitea 配置段，不产出配置工具。</summary>
public sealed class GiteaConfigFormat : IToolConfigFormat
{
    /// <summary>本格式的标识，配置目录下同名的文件承载该格式。</summary>
    public string Id => "gitea.json";

    /// <summary>解释一份 Gitea 配置，得到 Gitea 配置段。</summary>
    public ErrorOr<ToolConfigContent> Read(ToolConfigDocument document, ToolConfigContext context)
    {
        ErrorOr<GiteaAppConfig> app = GiteaConfigs.Parse(document.Text, document.Source);
        if (app.IsError)
        {
            return app.ErrorsOrEmptyList;
        }

        return new ToolConfigContent([], [new GiteaConfigSection(app.Value)]);
    }
}

/// <summary>Gitea 配置格式的注册入口。</summary>
public static class GiteaToolConfigs
{
    /// <summary>把 Gitea 配置格式注册进注册表。</summary>
    public static void RegisterInto(ToolConfigFormats formats) => formats.Register(new GiteaConfigFormat());
}
