using Kuroe.Host.Ability.GitLab.Configuration;
using Kuroe.Host.Ability.Tool.Json;

namespace Kuroe.Host.Ability.Tool.Implementation.GitLab;

/// <summary>随工具配置文档声明的 GitLab 配置段。存在配置段才启用 GitLab 工具与节点。</summary>
/// <param name="App">已校验的 GitLab 配置。</param>
public sealed record GitLabConfigSection(GitLabAppConfig App) : IToolConfigSection;
