using Kuroe.Host.Ability.Node.Llm;
using Kuroe.CodeFlow.Record.Contract;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Assistant.Dialogue;
using Kuroe.TestSupport;
using Kuroe.Host.Assistant.Dialogue.Flow;
using Kuroe.Host.Platform;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Host.Assistant.Tests.Dialogue;

/// <summary>内置对话的代码定义：回话参数、模式工具白名单与路径变量。</summary>
public sealed class DialogueFlowTests
{
    private const string DefaultLanguage = "中文";

    [Fact(DisplayName = "对话参数携带身份模式与语言系统提示")]
    public void DialogueParametersCarryTheIdentityModeAndLanguageSystemPrompt()
    {
        LlmParameters parameters = DialogueFlow.Parameters(DialogueMode.Read, DefaultLanguage, DialogueMode.Read.Tools);

        Assert.Equal(
            [
                "你是Kuroe的内置助手，直接回应用户的输入。回复内容写在正常输出里。",
                "当前为只读模式：只读取工作区与查询状态，不修改文件。",
                "使用「中文」语言母语者语言风格回答。",
            ],
            parameters.SystemPrompt);
        Assert.Null(parameters.Prompt);
    }

    [Fact(DisplayName = "对话参数使用配置的语言")]
    public void DialogueParametersUseTheConfiguredLanguage()
    {
        LlmParameters parameters = DialogueFlow.Parameters(DialogueMode.Edit, "English", DialogueMode.Edit.Tools);

        Assert.Equal(
            [
                "你是Kuroe的内置助手，直接回应用户的输入。回复内容写在正常输出里。",
                "当前为更改模式：可以修改工作区文件。仓库改动与构建、测试、格式化命令不在当前模式的能力范围。",
                "使用「English」语言母语者语言风格回答。",
            ],
            parameters.SystemPrompt);
    }

    [Fact(DisplayName = "对话流程按路径白名单只读工具")]
    public void DialogueFlowWhitelistsReadToolsByPath()
    {
        LlmParameters parameters = DialogueFlow.Parameters(DialogueMode.Read, DefaultLanguage, DialogueMode.Read.Tools);

        Assert.Equal(
            [
                new ToolPath("GetLocalTime"),
                new ToolPath("KuroeInfo"),
                new ToolPath("file/read"),
                new ToolPath("source"),
                new ToolPath("git/read"),
                new ToolPath("dotnet/read"),
            ],
            parameters.Tools);
    }

    [Fact(DisplayName = "对话流程按路径白名单编辑工具")]
    public void DialogueFlowWhitelistsEditToolsByPath()
    {
        LlmParameters parameters = DialogueFlow.Parameters(DialogueMode.Edit, DefaultLanguage, DialogueMode.Edit.Tools);

        Assert.Equal(
            [
                new ToolPath("GetLocalTime"),
                new ToolPath("KuroeInfo"),
                new ToolPath("file/read"),
                new ToolPath("file/write"),
                new ToolPath("source"),
                new ToolPath("git/read"),
                new ToolPath("dotnet/read"),
            ],
            parameters.Tools);
    }

    [Fact(DisplayName = "编辑模式不授予仓库或命令写入工具")]
    public void EditModeDoesNotGrantRepositoryOrCommandWriteTools()
    {
        LlmParameters parameters = DialogueFlow.Parameters(DialogueMode.Edit, DefaultLanguage, DialogueMode.Edit.Tools);

        Assert.DoesNotContain(parameters.Tools, tool => tool.Value == "git/write");
        Assert.DoesNotContain(parameters.Tools, tool => tool.Value == "dotnet/write");
        Assert.DoesNotContain(parameters.Tools, tool => tool.Value == "git/branch");
    }

    [Fact(DisplayName = "对话参数把工作区端口映射到工具根")]
    public void DialogueParametersMapTheWorkspacePortToToolRoots()
    {
        LlmParameters parameters = DialogueFlow.Parameters(DialogueMode.Read, DefaultLanguage, DialogueMode.Read.Tools);

        Assert.Equal(DialogueFlow.WorkspacePort.Value, parameters.ToolPorts["file"][PathVariables.RootName]);
        Assert.Equal(DialogueFlow.WorkspacePort.Value, parameters.ToolPorts["git"][PathVariables.RootName]);
        Assert.Equal(DialogueFlow.WorkspacePort.Value, parameters.ToolPorts["dotnet"][PathVariables.RootName]);
    }

    [Fact(DisplayName = "对话模式解析回退到只读")]
    public void DialogueModeParseFallsBackToRead()
    {
        Assert.Same(DialogueMode.Edit, DialogueMode.Parse("edit"));
        Assert.Same(DialogueMode.Edit, DialogueMode.Parse("EDIT"));
        Assert.Same(DialogueMode.Read, DialogueMode.Parse("unknown"));
        Assert.Same(DialogueMode.Read, DialogueMode.Parse(null));
    }

    [Fact(DisplayName = "回话参数使用会话给定的工具清单而不是模式默认值")]
    public void DialogueParametersUseTheSessionToolList()
    {
        IReadOnlyList<ToolPath> custom = [new ToolPath("file"), new ToolPath("GetLocalTime")];

        LlmParameters parameters = DialogueFlow.Parameters(DialogueMode.Read, DefaultLanguage, custom);

        Assert.Equal(custom, parameters.Tools);
    }

    [Fact(DisplayName = "切换模式把工具清单重置为模式默认白名单")]
    public void SelectingModeResetsToolsToTheModeWhitelist()
    {
        DialogueFlowState state = new(
            new StartInputs([]),
            "工作区",
            "示例模型",
            DefaultLanguage,
            DialogueMode.Read,
            [new ToolPath("GetLocalTime")]);

        Assert.Equal([new ToolPath("GetLocalTime")], state.Tools);

        state.SelectMode(DialogueMode.Edit);

        Assert.Equal(DialogueMode.Edit.Tools, state.Tools);
    }

    [Fact(DisplayName = "状态修改工具清单后回话参数与存档随之变化")]
    public void SelectingToolsChangesParametersAndRecord()
    {
        DialogueFlowState state = new(
            new StartInputs([]),
            "工作区",
            "示例模型",
            DefaultLanguage,
            DialogueMode.Read);

        state.SelectTools([new ToolPath("file/read"), new ToolPath("KuroeInfo/GetTask")]);

        Assert.Equal(
            [new ToolPath("file/read"), new ToolPath("KuroeInfo/GetTask")],
            state.Parameters.Tools);
        Assert.Equal("file/read\nKuroeInfo/GetTask", state.ToRecord().Values[DialogueFlow.ToolsKey]);
    }

    [Fact(DisplayName = "旧存档缺工具键时回退到模式默认白名单")]
    public void RestoringWithoutToolsFallsBackToTheModeWhitelist()
    {
        CodeFlowStateRecord saved = new(
            new StartInputs([]),
            FlowTexts.Empty,
            new Dictionary<string, string> { [DialogueFlow.ModeKey] = DialogueMode.Edit.Key });

        DialogueFlowState state = DialogueFlowState.From(saved, DefaultLanguage, "示例模型", "工作区").ThrowIfError();

        Assert.Equal(DialogueMode.Edit, state.Mode);
        Assert.Equal(DialogueMode.Edit.Tools, state.Tools);
    }

    [Fact(DisplayName = "存档带工具清单时恢复该清单，非法工具路径拒绝恢复")]
    public void RestoringUsesSavedToolsAndRejectsInvalidPaths()
    {
        CodeFlowStateRecord saved = new(
            new StartInputs([]),
            FlowTexts.Empty,
            new Dictionary<string, string>
            {
                [DialogueFlow.ModeKey] = DialogueMode.Read.Key,
                [DialogueFlow.ToolsKey] = "file/read\nKuroeInfo",
            });

        DialogueFlowState state = DialogueFlowState.From(saved, DefaultLanguage, "示例模型", "工作区").ThrowIfError();
        Assert.Equal([new ToolPath("file/read"), new ToolPath("KuroeInfo")], state.Tools);

        CodeFlowStateRecord bad = saved with
        {
            Values = new Dictionary<string, string>
            {
                [DialogueFlow.ModeKey] = DialogueMode.Read.Key,
                [DialogueFlow.ToolsKey] = "/bad",
            },
        };

        DialogueFlowState.From(bad, DefaultLanguage, "示例模型", "工作区").AssertErrorCode(DialogueErrorCodes.Tools);
    }

    [Fact(DisplayName = "空工具清单存档保存为空文本并可恢复为空清单")]
    public void EmptyToolsRoundTrip()
    {
        DialogueFlowState state = new(
            new StartInputs([]),
            "工作区",
            "示例模型",
            DefaultLanguage,
            DialogueMode.Read,
            []);
        CodeFlowStateRecord saved = state.ToRecord();

        Assert.Equal(string.Empty, saved.Values[DialogueFlow.ToolsKey]);
        Assert.Empty(DialogueFlowState.From(saved, DefaultLanguage, "示例模型", "工作区").ThrowIfError().Tools);
    }

    [Fact(DisplayName = "对话回复步骤是单个根路径")]
    public void DialogueReplyStepIsASingleRootPath()
    {
        Assert.Equal("回话", DialogueFlow.ReplyStep.Value);
    }
}