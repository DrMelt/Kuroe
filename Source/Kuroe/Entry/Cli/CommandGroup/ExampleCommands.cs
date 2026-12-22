using ErrorOr;
using Kuroe.Cli.ViewComponent;
using Kuroe.Host.FlowIntegration.Example;

namespace Kuroe.Cli.CommandGroup;

/// <summary>example 命令族：列出内置示例并在没有配置的工作目录创建示例文件。</summary>
internal sealed class ExampleCommands(CliSession session, CliOutput output)
{
    public int List()
    {
        PlainExampleView.List(output, session.Examples.All);

        return ExitCodes.Success;
    }

    public int Add(string name)
    {
        ErrorOr<FlowExampleInstall> installed = session.Examples.Install(name);
        if (installed.IsError)
        {
            output.Report(installed.ErrorsOrEmptyList);

            return ExitCodes.Failure;
        }

        output.Line($"已创建 {installed.Value.FlowFile}。");
        output.Line($"已创建 {installed.Value.HostStartInputsFile}。");

        return ExitCodes.Success;
    }
}