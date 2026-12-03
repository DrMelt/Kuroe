namespace Kuroe.ConsoleTui.Presentation;

/// <summary>通知区的可见行：保留最近若干行，可见行数不足时从末尾对齐，
/// 刚冲刷的一行始终落在可见区内，离开页面时可见全部保留行。</summary>
internal static class NoticeRows
{
    /// <summary>保留的行数，超出时丢弃最早的。</summary>
    public const int Capacity = 6;

    /// <summary>要画出的首行序号：行数不超过可见行数时从头画起，否则与末行对齐。</summary>
    /// <param name="lineCount">保留的行数。</param>
    /// <param name="rows">可见行数。</param>
    public static int FirstVisible(int lineCount, int rows) =>
        Math.Max(0, lineCount - Math.Max(0, rows));
}