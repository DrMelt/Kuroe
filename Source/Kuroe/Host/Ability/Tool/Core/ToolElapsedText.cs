using System.Globalization;

namespace Kuroe.Host.Ability.Tool;

/// <summary>工具执行耗时的文本：工具调用记录与交回模型的结果共用同一格式。</summary>
public static class ToolElapsedText
{
    /// <summary>耗时写成一行，不足 0.01 秒时给出下限。</summary>
    public static string Of(TimeSpan elapsed) =>
        elapsed.TotalSeconds < 0.01
            ? "执行耗时：<0.01 秒"
            : $"执行耗时：{elapsed.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture)} 秒";
}