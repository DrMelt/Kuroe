using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>批量替换中一个文件的结果：文件路径、替换处数、匹配起始行或失败原因。</summary>
/// <param name="File">文件的绝对路径。</param>
/// <param name="Replacements">替换处数，失败时为 0。</param>
/// <param name="Lines">匹配起始行号，从 1 起，同一行多处只留一个行号。</param>
/// <param name="Error">失败原因，成功时为 null。</param>
public sealed record TextReplaceFile(
    ResolvedPath File,
    int Replacements,
    IReadOnlyList<int> Lines,
    string? Error);