using Kuroe.Host.Ability.GitHub.Configuration;
using Kuroe.Host.Ability.Tool.Json;

namespace Kuroe.Host.Ability.Tool.Implementation.GitHub;

/// <summary>随工具配置文档声明的 GitHub App 配置段。存在配置段才启用 GitHub 工具与节点。</summary>
/// <param name="App">已校验的 GitHub App 配置。</param>
public sealed record GitHubConfigSection(GitHubAppConfig App) : IToolConfigSection;
