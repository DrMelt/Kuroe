namespace Kuroe.Presentation.Contract;

/// <summary>多行输入的提交规则：回车只换行，提交键交给编辑器识别，空内容视为取消。
/// 提交时换行归一为 \n，末尾换行不计入内容。</summary>
public static class MultilineText
{
    /// <summary>取编辑器当前文本作为提交结果，空内容时为空以表示取消。</summary>
    /// <param name="text">编辑器当前文本。</param>
    public static string? Submitted(string? text)
    {
        string content = (text ?? string.Empty).ReplaceLineEndings("\n").TrimEnd('\n');

        return content.Length == 0 ? null : content;
    }
}
