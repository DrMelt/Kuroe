namespace Kuroe.Host.Ability.Tool.Json;

/// <summary>一份工具配置文档：格式标识、来源标识与配置文本。来源只用于报错与显示，层内不解释其含义。</summary>
/// <param name="FormatId">配置格式的标识，装载时按它找到格式。</param>
/// <param name="Source">来源标识，报错时指出内容来自哪里。</param>
/// <param name="Text">配置文本。</param>
public sealed record ToolConfigDocument(string FormatId, string Source, string Text);