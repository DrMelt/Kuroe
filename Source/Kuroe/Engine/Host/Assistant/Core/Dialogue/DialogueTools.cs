using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;

namespace Kuroe.Host.Assistant.Dialogue;

/// <summary>会话工具清单的文本形态：每行或逗号分隔一个工具路径，空白项忽略，按给出顺序保序去重；
/// 非法路径给出错误。清单为空表示会话不放行任何工具，自动附带的契约工具、GetToolSchema 与 ListAvailableTools 不受影响。</summary>
public static class DialogueTools
{
    /// <summary>把多行文本解析为工具路径清单，非法路径一次给出全部错误。</summary>
    /// <param name="text">每行或逗号分隔一个工具路径。</param>
    public static ErrorOr<IReadOnlyList<ToolPath>> Parse(string? text) =>
        Parse(Segments(text));

    /// <summary>把字符串集合解析为工具路径清单，非法路径一次给出全部错误。</summary>
    /// <param name="paths">工具路径原文。</param>
    public static ErrorOr<IReadOnlyList<ToolPath>> Parse(IEnumerable<string> paths)
    {
        List<ToolPath> tools = [];
        HashSet<string> seen = new(StringComparer.Ordinal);
        List<Error> errors = [];

        foreach (string raw in paths)
        {
            string value = raw.Trim();
            if (value.Length == 0)
            {
                continue;
            }

            if (ToolPath.InvalidReason(value) is { } reason)
            {
                errors.Add(DialogueErrors.ToolPath(value, reason));
                continue;
            }

            if (seen.Add(value))
            {
                tools.Add(new ToolPath(value));
            }
        }

        return errors.Count > 0 ? errors : tools;
    }

    /// <summary>工具清单的一行文本，每行一个工具路径。</summary>
    /// <param name="tools">工具路径清单。</param>
    public static string Format(IReadOnlyList<ToolPath> tools) =>
        string.Join('\n', tools.Select(tool => tool.Value));

    /// <summary>把文本切分为条目：换行与逗号都作为分隔符，去掉首尾空白并忽略空白项。</summary>
    private static string[] Segments(string? text) =>
        string.IsNullOrWhiteSpace(text)
            ? []
            : text.Split(['\n', '\r', ',', '，'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
