using Kuroe.Host.FlowIntegration.Example;

namespace Kuroe.Cli.ViewComponent;

/// <summary>内置示例列表的纯文本呈现。</summary>
internal static class PlainExampleView
{
    /// <summary>列出示例名称、流程文件与说明，没有示例时给出提示。</summary>
    public static void List(CliOutput output, IReadOnlyList<FlowExample> examples)
    {
        if (examples.Count == 0)
        {
            output.Hint("没有内置示例。");

            return;
        }

        output.Line("示例\t文件\t说明");
        foreach (FlowExample example in examples)
        {
            output.Line($"{example.Name}\t{example.FlowFile}\t{example.Description}");
        }
    }
}