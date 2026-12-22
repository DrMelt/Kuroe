namespace Kuroe.Presentation.Contract;

/// <summary>需要再确认的动作：选项固定为保留现状在前、确认项在后，默认停在保留现状项，
/// 只有选中确认项才为真，取消也保持现状。</summary>
/// <param name="ConfirmLabel">确认项的文案。</param>
/// <param name="KeepLabel">保留现状项的文案。</param>
public sealed record Confirmation(string ConfirmLabel, string KeepLabel)
{
    /// <summary>默认选中的选项序号，取保留现状项。</summary>
    public const int DefaultIndex = 0;

    /// <summary>选项文案，按保留现状、确认的顺序。</summary>
    public IReadOnlyList<string> Choices => [KeepLabel, ConfirmLabel];

    /// <summary>把选中项折算成是否确认。取消按保留现状处理。</summary>
    public static bool Accepted(int index, bool canceled) => !canceled && index != DefaultIndex;
}
