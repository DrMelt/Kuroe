using ApiHub.Shared.Models;
using ErrorOr;
using Kuroe.Host.Composition.Catalogs;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Host.Platform;

namespace Kuroe.Console.Views;

/// <summary>错误到终端的统一输出与可恢复错误的操作指引。</summary>
internal sealed class ErrorView(Terminal terminal)
{
    public void Report(IEnumerable<Error> errors)
    {
        foreach (Error error in errors)
        {
            terminal.Error($"错误：{error.Code}：{error.Description}");
        }
    }

    /// <summary>不阻断启动的流程诊断：逐个给出流程装配提示。</summary>
    public void Warn(IEnumerable<Error> errors)
    {
        foreach (Error error in errors)
        {
            terminal.Hint(error.Description);
        }
    }

    /// <summary>模型不可用时给出可用操作：未选择时给出注册流程，名称合法但未注册时给出该模型的注册命令。
    /// 空或全空白的名称不给指引，按这样的名字注册无从下手。</summary>
    public void GuideModelRegistration(ModelService models, string? model)
    {
        if (model is null)
        {
            terminal.Hint("在「模型与提供商」菜单选择模型，没有已注册的模型时先注册。");
            return;
        }

        if (!string.IsNullOrWhiteSpace(model) && ModelName.Create(model.Trim()) is { IsError: false } parsed && !models.IsRegistered(parsed.Value))
        {
            terminal.Hint($"在「模型与提供商」菜单的「注册模型」里注册 {model}。");
        }
    }

    /// <summary>按错误码补充可操作提示，没有对应提示时没有输出。</summary>
    public void Guide(IEnumerable<Error> errors)
    {
        foreach (Error error in errors)
        {
            switch (error.Code)
            {
                case ErrorCodes.SettingsModelPath:
                    terminal.Hint("模型选择在「模型与提供商」菜单里切换。");
                    break;

                case ErrorCodes.SettingsNullValue:
                    terminal.Hint("清除设置用「设置」菜单里的「删除用户层设置」。");
                    break;

                case FlowErrorCodes.TaskNotFound:
                    terminal.Hint("在「任务」菜单里查看任务号。");
                    break;

                case FlowErrorCodes.ExecutionNotFound:
                    terminal.Hint("执行号全局递增，在「任务」菜单里逐级查看执行。");
                    break;

                case FlowErrorCodes.FlowNotFound:
                    terminal.Hint("在「流程」菜单里查看流程名。");
                    break;

                case FlowErrorCodes.FlowInvalidPath:
                    terminal.Hint("「流程」菜单导入时文件路径相对工作目录解析，路径非法时换一个写法。");
                    break;

                case FlowErrorCodes.FlowEntry or FlowErrorCodes.FlowComposition or FlowErrorCodes.FlowName
                    or FlowErrorCodes.FlowFormat:
                    terminal.Hint("流程文件是工作目录 `.kuroe/` 下任意层级的 `.node.json` 与 `.flow.json`，改完在「流程」菜单刷新。");
                    break;

                case ErrorCodes.ToolDuplicate or ErrorCodes.ToolInvalid or ErrorCodes.ToolFormat:
                    terminal.Hint("命令工具文件是工作目录 `.kuroe/` 下的 tools.json，改完在「工具」菜单确认是否加载成功。");
                    break;

                case ErrorCodes.TaskStartInput:
                    terminal.Hint("检查工作目录 `.kuroe/` 下 hostStartInputs.json 的流程名、开始端口与宿主输入名，改完重启 Kuroe。");
                    break;
            }
        }
    }
}
