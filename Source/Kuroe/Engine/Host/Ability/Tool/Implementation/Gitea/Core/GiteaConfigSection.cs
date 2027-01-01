using Kuroe.Host.Ability.Gitea.Configuration;
using Kuroe.Host.Ability.Tool.Json;

namespace Kuroe.Host.Ability.Tool.Implementation.Gitea;

/// <summary>随工具配置文档声明的 Gitea 配置段。存在配置段才启用 Gitea 工具与节点。</summary>
/// <param name="App">已校验的 Gitea 配置。</param>
public sealed record GiteaConfigSection(GiteaAppConfig App) : IToolConfigSection;
