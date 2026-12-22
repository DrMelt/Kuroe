namespace Kuroe.Presentation.Contract;

/// <summary>一次带框选择的结果：选中项与是否取消。</summary>
/// <param name="Value">取值，取消时为调用方给出的取消项。</param>
/// <param name="Canceled">是否按 Esc 取消。</param>
public sealed record MenuChoice<T>(T Value, bool Canceled);
