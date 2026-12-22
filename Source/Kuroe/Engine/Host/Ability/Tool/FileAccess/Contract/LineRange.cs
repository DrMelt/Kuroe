using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>工具实参里的行号范围，行号从 1 起。缺省值由调用方给定，取 0 表示该行号必填，To 为空表示没有结束行。</summary>
public readonly record struct LineRange(int From, int? To)
{
    /// <summary>起始行号的参数名。</summary>
    public const string FromName = "from";

    /// <summary>结束行号的参数名。</summary>
    public const string ToName = "to";

    /// <summary>从起始行号与结束行号取范围，缺省取给定量；小于 1 或结束行号小于起始行号时给出拒绝错误。</summary>
    public static ErrorOr<LineRange> Resolve(int? from, int? to, int defaultFrom, int? defaultTo)
    {
        int start = from ?? defaultFrom;

        if (start < 1)
        {
            return ToolErrors.Argument($"参数 {FromName} 要从 1 起，收到 {start}。");
        }

        int? end = to ?? defaultTo;

        if (end is { } last)
        {
            if (last < 1)
            {
                return ToolErrors.Argument($"参数 {ToName} 要从 1 起，收到 {last}。");
            }

            if (last < start)
            {
                return ToolErrors.Argument(
                    $"参数 {ToName} 不能小于起始行号 {FromName}，收到 {last}，起始行号 {start}。");
            }
        }

        return new LineRange(start, end);
    }
}
