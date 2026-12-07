namespace Kuroe.Maf.Definition;

/// <summary>MAF 输出端口计划的查找：区分由执行产出的端口与装配期固定常量端口。</summary>
public static class MafOutputPortRules
{
    /// <summary>端口是否为固定常量端口：值在装配期确定，不由执行产出。</summary>
    public static bool IsFixedConstant(this MafOutputPort port) => port.Constant && port.Value is not null;

    /// <summary>由执行产出的端口，按声明序：排除固定常量端口。</summary>
    public static IReadOnlyList<MafOutputPort> ExecutablePorts(this IReadOnlyList<MafOutputPort> ports) =>
        [.. ports.Where(port => !port.IsFixedConstant())];
}