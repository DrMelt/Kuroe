using ErrorOr;
using Kuroe.CodeFlow.Record.Contract;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Host.Ability.Node.Llm;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.Assistant.Dialogue.Flow;

/// <summary>对话流程状态：开始输入、工作区、模型、语言、模式与工具清单。</summary>
internal sealed class DialogueFlowState(
    StartInputs inputs,
    string workspace,
    string model,
    string language,
    DialogueMode mode,
    IReadOnlyList<ToolPath>? tools = null) : IFlowState
{
    /// <inheritdoc/>
    public StartInputs Inputs { get; } = inputs;

    /// <summary>工作区根目录。</summary>
    internal string Workspace { get; } = workspace;

    /// <summary>执行使用的模型名。</summary>
    internal string Model { get; } = model;

    /// <summary>回复语言。</summary>
    internal string Language { get; } = language;

    /// <summary>当前模式。</summary>
    internal DialogueMode Mode { get; private set; } = mode;

    /// <summary>当前会话的工具清单。为空表示会话不放行任何白名单工具，自动附带的契约工具、GetToolSchema 与 ListAvailableTools 不受影响。</summary>
    internal IReadOnlyList<ToolPath> Tools { get; private set; } = tools ?? mode.Tools;

    /// <summary>开始端口文本。</summary>
    internal FlowTexts StartTexts { get; } = new(
        inputs.Values.ToDictionary(input => input.Port, input => input.Text));

    /// <summary>回话执行参数，工具清单取会话当前的工具清单。</summary>
    internal LlmParameters Parameters => DialogueFlow.Parameters(Mode, Language, Tools);

    /// <summary>按任务取对话流程状态。</summary>
    internal static DialogueFlowState Of(ITaskFlowView task) =>
        task.FlowState as DialogueFlowState
        ?? throw new InvalidOperationException("任务不是对话流程。");

    /// <summary>从存档状态重建流程状态，调用方给出缺失项的取值。工具清单缺失时回退到模式的默认白名单。</summary>
    internal static ErrorOr<DialogueFlowState> From(
        CodeFlowStateRecord saved,
        string language,
        string model,
        string workspace)
    {
        DialogueMode mode = DialogueMode.Parse(saved.Values.GetValueOrDefault(DialogueFlow.ModeKey));
        if (!saved.Values.TryGetValue(DialogueFlow.ToolsKey, out string? toolText))
        {
            return new DialogueFlowState(saved.Inputs, workspace, model, language, mode);
        }

        ErrorOr<IReadOnlyList<ToolPath>> tools = DialogueTools.Parse(toolText);
        if (tools.IsError)
        {
            return tools.ErrorsOrEmptyList;
        }

        return new DialogueFlowState(saved.Inputs, workspace, model, language, mode, tools.Value);
    }

    /// <summary>切换模式，并把工具清单重置为该模式的默认白名单；下一轮执行按新工具面建立。</summary>
    internal void SelectMode(DialogueMode mode)
    {
        Mode = mode;
        Tools = mode.Tools;
    }

    /// <summary>修改会话的工具清单，下一轮执行按新清单建立工具面。</summary>
    internal void SelectTools(IReadOnlyList<ToolPath> tools) => Tools = tools;

    /// <summary>流程状态记录：开始状态、开始端口文本与存档值。</summary>
    internal CodeFlowStateRecord ToRecord() => new(Inputs, StartTexts, Values());

    /// <summary>存档里的状态值。</summary>
    private Dictionary<string, string> Values() =>
        new()
        {
            [DialogueFlow.WorkspaceKey] = Workspace,
            [DialogueFlow.ModelKey] = Model,
            [DialogueFlow.LanguageKey] = Language,
            [DialogueFlow.ModeKey] = Mode.Key,
            [DialogueFlow.ToolsKey] = DialogueTools.Format(Tools),
        };
}