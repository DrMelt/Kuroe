namespace Kuroe.Host.Ability.Tool.Surface.Contract.Record;

/// <summary>一次工具调用的记录：路径、实参、结果与失败状态。</summary>
/// <param name="Name">工具路径，过程记录与展示按它写出。</param>
/// <param name="Arguments">调用参数的 JSON 文本，无参时为空对象。</param>
/// <param name="Outcome">工具返回的 JSON 文本，失败时为错误 envelope。</param>
/// <param name="Failed">该次调用是否失败。</param>
public sealed record ToolCallRecord(string Name, string Arguments, string Outcome, bool Failed);
