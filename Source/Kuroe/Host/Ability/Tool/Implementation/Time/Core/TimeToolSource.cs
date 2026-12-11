using Kuroe.Host.Ability.Tool.Contract;

namespace Kuroe.Host.Ability.Tool.Implementation.Time;

/// <summary>系统时间工具源，只在本轮放行时创建函数。</summary>
/// <param name="time">读取本地时间的来源。</param>
public sealed class TimeToolSource(TimeProvider time) : ToolSource(
[
    ToolEntry.Of(TimeTool.Definition, () => new TimeTool(time).Function),
])
{
}
