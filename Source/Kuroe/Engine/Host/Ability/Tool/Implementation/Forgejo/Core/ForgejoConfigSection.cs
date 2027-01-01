using Kuroe.Host.Ability.Forgejo.Configuration;
using Kuroe.Host.Ability.Tool.Json;

namespace Kuroe.Host.Ability.Tool.Implementation.Forgejo;

/// <summary>随工具配置文档声明的 Forgejo 配置段。存在配置段才启用 Forgejo 工具与节点。</summary>
/// <param name="App">已校验的 Forgejo 配置。</param>
public sealed record ForgejoConfigSection(ForgejoAppConfig App) : IToolConfigSection;
