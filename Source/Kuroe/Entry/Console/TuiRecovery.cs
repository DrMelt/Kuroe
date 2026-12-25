using ErrorOr;

namespace Kuroe.Console;

/// <summary>启动恢复的报错出口：把启动结果里的恢复失败逐条写到 stderr。恢复失败是否阻断不在这里判定。</summary>
/// <param name="output">stderr 写出端口。</param>
internal sealed class TuiRecovery(TuiOutput output)
{
    /// <summary>逐条报出恢复失败的说明。</summary>
    public void Report(IReadOnlyList<Error> failures) => output.Report(failures);
}
