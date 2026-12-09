using System.Globalization;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Records;

/// <summary>过程记录里的工具执行耗时文本；模型结果使用 elapsedSeconds。</summary>
public static class ToolElapsedText
{
    /// <summary>耗时写成一行，不足 0.01 秒时给出下限。</summary>
    public static string Of(TimeSpan elapsed) =>
        elapsed.TotalSeconds < 0.01
            ? "执行耗时：<0.01 秒"
            : $"执行耗时：{elapsed.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture)} 秒";
}