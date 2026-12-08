namespace Kuroe.Console.Input;

/// <summary>一次带框选择的结果：选中项与是否取消。</summary>
/// <param name="Value">取值，取消时为调用方给出的取消项。</param>
/// <param name="Canceled">是否按 Esc 取消。</param>
internal sealed record MenuChoice<T>(T Value, bool Canceled)
{
    /// <summary>选中项的结果。</summary>
    public static MenuChoice<T> Picked(T value) => new(value, false);

    /// <summary>取消的结果。</summary>
    public static MenuChoice<T> Escape(T cancel) => new(cancel, true);
}