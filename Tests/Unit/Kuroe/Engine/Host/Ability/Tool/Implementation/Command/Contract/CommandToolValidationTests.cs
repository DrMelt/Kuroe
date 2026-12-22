using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Platform;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.Command.Contract.Tests;

/// <summary>命令定义的模板一致性规则。</summary>
public sealed class CommandToolValidationTests
{
    [Fact(DisplayName = "模板原因接受一致的定义")]
    public void TemplateReasonsAcceptAConsistentDefinition()
    {
        CommandToolDefinition definition = new(
            new ToolPath("Test"),
            "说明",
            [
                CommandToolParameter.TextList(new ToolName("files"), "列表", required: true),
                CommandToolParameter.Flag(new ToolName("staged"), "开关", defaultFlag: false),
                CommandToolParameter.Text(new ToolName("revision"), "修订", required: true),
            ],
            [
                new("tool", null),
                new("--staged", CommandToolFlagCondition.IsTrue(new ToolName("staged"))),
                new("--files={files}", null),
                new("{revision}", null),
            ],
            WorkingPath: "{root}",
            Variables: [PathVariables.RootName]);

        Assert.Empty(CommandToolValidation.TemplateReasons(definition));
    }

    [Fact(DisplayName = "模板原因接受多个列表占位符")]
    public void TemplateReasonsAcceptMultipleListPlaceholders()
    {
        CommandToolDefinition definition = new(
            new ToolPath("Test"),
            "说明",
            [
                CommandToolParameter.TextList(new ToolName("files"), "列表"),
                CommandToolParameter.TextList(new ToolName("others"), "列表"),
            ],
            [new("tool", null), new("{files}:{others}", null)]);

        Assert.Empty(CommandToolValidation.TemplateReasons(definition));
    }

    [Fact(DisplayName = "模板原因拒绝未关联的布尔参数")]
    public void TemplateReasonsRejectUnlinkedFlag()
    {
        CommandToolDefinition definition = new(
            new ToolPath("Test"),
            "说明",
            [CommandToolParameter.Flag(new ToolName("staged"), "开关", defaultFlag: false)],
            [new("tool", null)]);

        Assert.Contains(
            CommandToolValidation.TemplateReasons(definition),
            reason => reason.Contains("没有被任何模板项的出现条件引用", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "模板原因拒绝同名变量与参数")]
    public void TemplateReasonsRejectVariableAndParameterWithSameName()
    {
        CommandToolDefinition definition = new(
            new ToolPath("Test"),
            "说明",
            [CommandToolParameter.Path(new ToolName("root"), "路径")],
            [new("tool", null), new("{root}", null)],
            Variables: [PathVariables.RootName]);

        Assert.Contains(
            CommandToolValidation.TemplateReasons(definition),
            reason => reason.Contains("与参数同名", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "校验对不一致定义抛出错误")]
    public void EnsureValidThrowsForAnInconsistentDefinition()
    {
        CommandToolDefinition definition = new(
            new ToolPath("Test"),
            "说明",
            [CommandToolParameter.TextList(new ToolName("files"), "列表")],
            [new("tool", null)]);

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => CommandToolValidation.EnsureValid([definition]));

        Assert.Contains("参数 files 已声明但没有出现在模板里", error.Message, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "模板原因接受带变量前缀的项")]
    public void TemplateReasonsAcceptVariablePrefixedItem()
    {
        CommandToolDefinition definition = new(
            new ToolPath("Test"),
            "说明",
            [],
            [new("{root}/src", null)],
            Variables: [PathVariables.RootName]);

        Assert.Empty(CommandToolValidation.TemplateReasons(definition));
    }

    [Fact(DisplayName = "模板原因接受工作路径引用的根变量")]
    public void TemplateReasonsAcceptRootVariableUsedByWorkingPath()
    {
        CommandToolDefinition definition = new(
            new ToolPath("Test"),
            "说明",
            [],
            [new("tool", null)],
            WorkingPath: "{root}",
            Variables: [PathVariables.RootName]);

        Assert.Empty(CommandToolValidation.TemplateReasons(definition));
    }

    [Fact(DisplayName = "模板原因拒绝模板与工作路径都未使用的变量")]
    public void TemplateReasonsRejectAVariableUnusedByTemplateOrWorkingPath()
    {
        CommandToolDefinition definition = new(
            new ToolPath("Test"),
            "说明",
            [],
            [new("tool", null)],
            Variables: [PathVariables.RootName]);

        Assert.Contains(
            CommandToolValidation.TemplateReasons(definition),
            reason => reason.Contains("没有被模板或 WorkingPath 引用", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "工作路径占位符必须声明为路径变量")]
    public void TemplateReasonsRejectAWorkingPathPlaceholderWithoutAVariable()
    {
        CommandToolDefinition definition = new(
            new ToolPath("Test"),
            "说明",
            [],
            [new("tool", null)],
            WorkingPath: "{missing}");

        Assert.Contains(
            CommandToolValidation.TemplateReasons(definition),
            reason => reason.Contains("WorkingPath 的占位符 {missing} 没有对应的路径变量声明", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "工作路径占位符不能是参数")]
    public void TemplateReasonsRejectAParameterInTheWorkingPath()
    {
        CommandToolDefinition definition = new(
            new ToolPath("Test"),
            "说明",
            [CommandToolParameter.Path(new ToolName("src"), "路径")],
            [new("tool", null), new("{src}", null)],
            WorkingPath: "{src}");

        Assert.Contains(
            CommandToolValidation.TemplateReasons(definition),
            reason => reason.Contains("是参数，不能作为程序工作目录", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "模板原因拒绝条件引用未声明的参数")]
    public void TemplateReasonsRejectAConditionReferencingAnUndeclaredParameter()
    {
        CommandToolDefinition definition = new(
            new ToolPath("Test"),
            "说明",
            [],
            [new("tool", null), new("--x", CommandToolPresenceCondition.Given(new ToolName("missing")))]);

        Assert.Contains(
            CommandToolValidation.TemplateReasons(definition),
            reason => reason.Contains("未声明的参数", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "模板原因拒绝非布尔参数的真假判断")]
    public void TemplateReasonsRejectATruthJudgementOnANonFlagParameter()
    {
        CommandToolDefinition definition = new(
            new ToolPath("Test"),
            "说明",
            [CommandToolParameter.Text(new ToolName("value"), "值")],
            [new("tool", null), new("--x", CommandToolFlagCondition.IsTrue(new ToolName("value")))]);

        Assert.Contains(
            CommandToolValidation.TemplateReasons(definition),
            reason => reason.Contains("不能判断真假", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "模板原因拒绝空的条件组合")]
    public void TemplateReasonsRejectAnEmptyConditionGroup()
    {
        CommandToolDefinition definition = new(
            new ToolPath("Test"),
            "说明",
            [],
            [new("tool", null), new("--x", new CommandToolAllCondition([]))]);

        Assert.Contains(
            CommandToolValidation.TemplateReasons(definition),
            reason => reason.Contains("组合不能为空", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "模板原因拒绝重复或未声明的互斥参数")]
    public void TemplateReasonsRejectDuplicateOrUndeclaredGroupParameters()
    {
        CommandToolParameter value = CommandToolParameter.Text(new ToolName("value"), "值");
        CommandToolDefinition definition = new(
            new ToolPath("Test"),
            "说明",
            [value],
            [new("tool", null), new("{value}", null)],
            Groups:
            [
                new CommandToolParameterGroup([value.Name, value.Name]),
                new CommandToolParameterGroup([new ToolName("missing")]),
            ]);

        IReadOnlyList<string> reasons = CommandToolValidation.TemplateReasons(definition);

        Assert.Contains(reasons, reason => reason.Contains("重复参数 value", StringComparison.Ordinal));
        Assert.Contains(reasons, reason => reason.Contains("未声明的参数 missing", StringComparison.Ordinal));
    }
}
