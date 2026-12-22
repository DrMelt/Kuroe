using Kuroe.Kernel.Execution.Contract.PortContract;

namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>执行产出到展示端口的映射：端口产出逐端口给出，文本产出写在一个内容端口上。</summary>
public static class FlowExecutionOutputs
{
    /// <summary>文本产出使用的展示端口名。</summary>
    public const string ContentPort = "内容";

    /// <summary>把一次执行的产出映射为展示端口，没有产出时为空集合。</summary>
    public static IReadOnlyList<FlowPortView> Of(ExecutionOutput? output) => output switch
    {
        null => [],
        { Kind: ExecutionOutputKind.Content } content => [new FlowPortView(ContentPort, "Text", content.Content)],
        { Values: var values } => [.. values.Select(Port)],
    };

    private static FlowPortView Port(ExecutionOutputValue value) =>
        new(value.Port.Value, "Text", value.Text, value.Fires);
}