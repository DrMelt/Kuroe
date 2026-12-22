namespace Kuroe.Kernel.Execution.Contract.PortContract;

/// <summary>端口取值的一段内容：文本、来源描述与不透明来源标识。</summary>
public sealed record ExecutionValuePart(
    string Text,
    string? Source = null,
    string? SourceKey = null);
