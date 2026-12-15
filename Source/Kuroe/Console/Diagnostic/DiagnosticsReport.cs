using ErrorOr;
using Kuroe.Console.Presentation;
using Kuroe.Console.PortContract;
using Kuroe.Host.Platform;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Console.Diagnostic;

/// <summary>错误、可恢复错误的操作指引、动作结果与改动未生效说明的唯一出口：都经上屏端口写出，
/// 指引指向的页面菜单名取自同一常量表。</summary>
/// <param name="output">上屏端口。</param>
internal sealed class DiagnosticsReport(IOutputPort output)
{
    /// <summary>改动没有生效时的收尾说明。</summary>
    public const string NotApplied = "未生效。";

    /// <summary>交付回答失败的错误码，与宿主等待功能的回答错误码一致。</summary>
    private const string AnswerFailed = "Task.Answer";

    /// <summary>交付审批失败的错误码，与宿主等待功能的审批错误码一致。</summary>
    private const string ApproveFailed = "Task.Approve";

    /// <summary>按错误码与说明逐条写出错误行。</summary>
    public void Errors(IEnumerable<Error> errors)
    {
        foreach (Error error in errors)
        {
            output.Line($"错误：{error.Code}：{error.Description}", Tone.Error);
        }
    }

    /// <summary>一组错误的完整交代：错误行、按错误码给出的指引与未生效说明。</summary>
    public void Reject(IEnumerable<Error> errors)
    {
        Error[] reported = [.. errors];

        Errors(reported);
        Guide(reported);
        output.Line(NotApplied, Tone.Warning);
    }

    /// <summary>动作成功的唯一一行结果。</summary>
    /// <param name="text">结果文案，取自命令文案表。</param>
    public void Result(string text) => output.Line(text, Tone.Success);

    /// <summary>动作失败的交代：错误行与按错误码给出的指引，不写成功结果。</summary>
    /// <param name="errors">动作返回的错误。</param>
    public void Failed(IEnumerable<Error> errors)
    {
        Error[] reported = [.. errors];

        Errors(reported);
        Guide(reported);
    }

    /// <summary>一行只作阅读的次要信息，例如开始端口里的只读行。</summary>
    /// <param name="text">要写出的文案。</param>
    public void Note(string text) => output.Line(text, Tone.Hint);

    /// <summary>一行不阻断动作的警告，例如会话忙碌时的拒绝发送。</summary>
    /// <param name="text">要写出的文案。</param>
    public void Warn(string text) => output.Line(text, Tone.Warning);

    /// <summary>不阻断启动的提示，逐条按次要信息写出。</summary>
    public void Hints(IEnumerable<Error> warnings)
    {
        foreach (Error warning in warnings)
        {
            output.Line(warning.Description, Tone.Hint);
        }
    }

    /// <summary>按错误码补充可操作指引，没有对应指引时不输出。</summary>
    public void Guide(IEnumerable<Error> errors)
    {
        foreach (Error error in errors)
        {
            if (Guidance(error.Code) is { } hint)
            {
                output.Line(hint, Tone.Hint);
            }
        }
    }

    /// <summary>错误码到操作指引的唯一映射，指引点名页面菜单。</summary>
    private static string? Guidance(string code) => code switch
    {
        ErrorCodes.SettingsModelPath => $"模型选择在「{PageNames.Catalog}」菜单里切换。",
        ErrorCodes.SettingsNullValue => $"清除设置用「{PageNames.Settings}」菜单里的「删除用户层设置」。",
        FlowErrorCodes.TaskNotFound => $"在「{PageNames.Tasks}」菜单里查看任务号。",
        FlowErrorCodes.ExecutionNotFound => $"执行号全局递增，在「{PageNames.Tasks}」菜单里逐级查看执行。",
        FlowErrorCodes.FlowNotFound => $"在「{PageNames.Flows}」菜单里查看流程名。",
        FlowErrorCodes.FlowInvalidPath => $"「{PageNames.Flows}」菜单导入时文件路径相对工作目录解析，路径非法时换一个写法。",
        FlowErrorCodes.FlowEntry or FlowErrorCodes.FlowComposition or FlowErrorCodes.FlowName
            or FlowErrorCodes.FlowFormat =>
            $"流程文件是工作目录 `.kuroe/` 下任意层级的 `.node.json` 与 `.flow.json`，改完在「{PageNames.Flows}」菜单刷新。",
        ErrorCodes.ToolDuplicate or ErrorCodes.ToolCallName or ErrorCodes.ToolInvalid or ErrorCodes.ToolFormat =>
            $"命令工具文件是工作目录 `.kuroe/` 下的 tools.json，改完在「{PageNames.Tools}」菜单确认是否加载成功。",
        ErrorCodes.TaskStartInput =>
            "检查工作目录 `.kuroe/` 下 hostStartInputs.json 的流程名、开始端口与宿主输入名，改完重启 Kuroe。",
        FlowErrorCodes.TaskPaused => $"任务已暂停，在「{PageNames.Tasks}」菜单里恢复后再操作。",
        FlowErrorCodes.TaskTerminated => $"任务已终止，在「{PageNames.Tasks}」菜单里另提交一个任务。",
        AnswerFailed or ApproveFailed or FlowErrorCodes.TaskAnswerEmpty or FlowErrorCodes.TaskAnswerAmbiguous =>
            $"在「{PageNames.Tasks}」菜单里查看任务的等待节点。",
        _ => null,
    };
}