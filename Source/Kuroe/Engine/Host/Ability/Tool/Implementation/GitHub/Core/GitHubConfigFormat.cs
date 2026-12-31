using ErrorOr;
using Kuroe.Host.Ability.GitHub.Configuration;
using Kuroe.Host.Ability.Tool.Json;

namespace Kuroe.Host.Ability.Tool.Implementation.GitHub;

/// <summary>GitHub 配置格式的解释：把 github.json 解释成 GitHub App 配置段，不产出配置工具。</summary>
public sealed class GitHubConfigFormat : IToolConfigFormat
{
    /// <summary>本格式的标识，配置目录下同名的文件承载该格式。</summary>
    public string Id => "github.json";

    /// <summary>解释一份 GitHub 配置，得到 GitHub App 配置段。</summary>
    public ErrorOr<ToolConfigContent> Read(ToolConfigDocument document, ToolConfigContext context)
    {
        ErrorOr<GitHubAppConfig> app = GitHubConfigs.Parse(document.Text, document.Source);
        if (app.IsError)
        {
            return app.ErrorsOrEmptyList;
        }

        return new ToolConfigContent([], [new GitHubConfigSection(app.Value)]);
    }
}

/// <summary>GitHub 配置格式的注册入口。</summary>
public static class GitHubToolConfigs
{
    /// <summary>把 GitHub 配置格式注册进注册表。</summary>
    public static void RegisterInto(ToolConfigFormats formats) => formats.Register(new GitHubConfigFormat());
}
