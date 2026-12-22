namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>原文下标对应的行号与行内偏移。</summary>
/// <param name="Line">行号，从 1 起。</param>
/// <param name="Offset">行内偏移，从 0 起。</param>
public readonly record struct TextFilePosition(int Line, int Offset);
