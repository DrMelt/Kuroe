using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.Command.Contract.Tests;

/// <summary>命令工具：模板展开按命令行断言，全程不起进程。</summary>
public sealed class CommandToolTemplateTests
{
    [Fact(DisplayName = "展开拒绝缺失必填项并省略空的可选列表")]
    public void ExpandRejectsRequiredMissingAndOmitsEmptyOptionalList()
    {
        // 缺参与空列表在必填时都在展开期拒绝，不启动进程
        Assert.Equal("缺少参数 files。", Rejected(Texts(["cmd", "/c", "echo", "{files}"]), [RequiredFileParameter], Given()));
        Assert.Equal("缺少参数 files。",
            Rejected(Texts(["cmd", "/c", "echo", "{files}"]), [RequiredFileParameter], Given(("files", Array.Empty<string>()))));

        // 非必填空列表：占位参数项消失，命令只带周围文字
        Assert.Equal(
            ["cmd", "/c", "echo", "开始", "结束"],
            Argv(Texts(["cmd", "/c", "echo", "开始", "{files}", "结束"]), [FileParameter], Given(("files", Array.Empty<string>()))));
    }

    [Fact(DisplayName = "展开为每个列表值生成一个实参")]
    public void ExpandSpawnsOneArgumentPerListValue()
    {
        Assert.Equal(
            ["cmd", "/c", "echo", "一", "二"],
            Argv(Texts(["cmd", "/c", "echo", "{files}"]), [FileParameter], Given(("files", ListValues))));
    }

    [Fact(DisplayName = "展开把不含占位符的项作为单个实参")]
    public void ExpandKeepsItemWithoutPlaceholderAsSingleArgument()
    {
        // 无占位符的项整体是一个参数项，不做拆分
        Assert.Equal(
            ["cmd", "/c", "echo", "开始 结束"],
            Argv(Texts(["cmd", "/c", "echo", "开始 结束"]), [], Given()));
    }

    [Fact(DisplayName = "展开携带标量与列表值")]
    public void ExpandCarriesScalarAndListValues()
    {
        Assert.Equal(
            ["cmd", "/c", "echo", "开始", "你好", "一", "二"],
            Argv(Texts(["cmd", "/c", "echo", "开始", "{text}", "{files}"]), [TextParameter, FileParameter], Given(("text", "你好"), ("files", ListValues))));
    }

    [Fact(DisplayName = "展开把标量空字符串视为已给值")]
    public void ExpandTreatsScalarEmptyStringAsGivenValue()
    {
        Assert.Equal(
            ["cmd", "/c", "echo", ""],
            Argv(Texts(["cmd", "/c", "echo", "{text}"]), [TextParameter], Given(("text", ""))));
    }

    [Fact(DisplayName = "展开在关联项缺失时省略配置项")]
    public void ExpandOmitsConfiguredItemWhenLinkedMissing()
    {
        IReadOnlyList<CommandToolTemplateItem> template =
            Linked(("cmd", null), ("/c", null), ("echo", null), ("开始", null), ("--app={token}", IsGiven("token")), ("结束", null));

        Assert.Equal(["cmd", "/c", "echo", "开始", "结束"], Argv(template, [TokenParameter], Given()));
        Assert.Equal(["cmd", "/c", "echo", "开始", "--app=x", "结束"], Argv(template, [TokenParameter], Given(("token", "x"))));
    }

    [Fact(DisplayName = "展开在关联布尔为真时加入固定文本项")]
    public void ExpandAddsFixedTextItemWhenLinkedFlagIsTrue()
    {
        IReadOnlyList<CommandToolTemplateItem> template =
            Linked(("cmd", null), ("/c", null), ("echo", null), ("开始", null), ("--staged", IsTrue("staged")), ("结束", null));

        Assert.Equal(["cmd", "/c", "echo", "开始", "--staged", "结束"], Argv(template, [StagedParameter], Given(("staged", true))));
        Assert.Equal(["cmd", "/c", "echo", "开始", "结束"], Argv(template, [StagedParameter], Given(("staged", false))));
        Assert.Equal(["cmd", "/c", "echo", "开始", "结束"], Argv(template, [StagedParameter], Given()));
    }

    [Fact(DisplayName = "展开区分未给出、给出与默认布尔")]
    public void ExpandDistinguishesMissingGivenAndDefaultFlag()
    {
        IReadOnlyList<CommandToolTemplateItem> template =
            Linked(
                ("cmd", null),
                ("--missing", IsMissing("token")),
                ("--given", IsGiven("staged")),
                ("--off", IsFalse("staged")));

        Assert.Equal(
            ["cmd", "--missing", "--given", "--off"],
            Argv(template, [TokenParameter, StagedParameter], Given(("staged", false))));
        Assert.Equal(
            ["cmd", "--off"],
            Argv(template, [TokenParameter, StagedParameter], Given(("token", "x"))));
    }

    [Fact(DisplayName = "展开按组合条件判断参数项")]
    public void ExpandUsesCombinedConditions()
    {
        IReadOnlyList<CommandToolTemplateItem> template =
            Linked(
                ("cmd", null),
                ("--all", All(IsTrue("staged"), IsTrue("force"))),
                ("--any", Any(IsTrue("staged"), IsTrue("force"))),
                ("--not", Not(IsTrue("staged"))));

        Assert.Equal(
            ["cmd", "--all", "--any"],
            Argv(template, [StagedParameter, ForceParameter], Given(("staged", true), ("force", true))));
        Assert.Equal(
            ["cmd", "--not"],
            Argv(template, [StagedParameter, ForceParameter], Given(("staged", false))));
        Assert.Equal(
            ["cmd", "--any", "--not"],
            Argv(template, [StagedParameter, ForceParameter], Given(("force", true))));
    }

    [Fact(DisplayName = "展开随列表参数省略固定文本项")]
    public void ExpandOmitsFixedTextItemWithItsListParameter()
    {
        IReadOnlyList<CommandToolTemplateItem> template =
            Linked(("cmd", null), ("/c", null), ("echo", null), ("开始", null), ("--", IsGiven("files")), ("{files}", null));

        Assert.Equal(["cmd", "/c", "echo", "开始", "--", "一", "二"], Argv(template, [FileParameter], Given(("files", ListValues))));
        Assert.Equal(["cmd", "/c", "echo", "开始"], Argv(template, [FileParameter], Given(("files", Array.Empty<string>()))));
    }

    [Fact(DisplayName = "展开在关联必填项缺失时拒绝配置项")]
    public void ExpandRejectsConfiguredItemWhenLinkedRequiredMissing()
    {
        IReadOnlyList<CommandToolTemplateItem> template =
            Linked(("cmd", null), ("/c", null), ("echo", null), ("--app={token}", IsGiven("token")));

        Assert.Equal("缺少参数 token。", Rejected(template, [RequiredTokenParameter], Given()));
    }

    [Fact(DisplayName = "展开在可选内联项缺失时保留字面占位符")]
    public void ExpandKeepsLiteralPlaceholderWhenOptionalInlineMissing()
    {
        IReadOnlyList<CommandToolTemplateItem> template =
            Linked(("cmd", null), ("/c", null), ("echo", null), ("--app={token}", null));

        Assert.Equal(["cmd", "/c", "echo", "--app={token}"], Argv(template, [TokenParameter], Given()));
    }

    [Fact(DisplayName = "展开在已给值旁保留缺失的可选占位符")]
    public void ExpandKeepsMissingOptionalPlaceholderAlongsideGivenOnes()
    {
        IReadOnlyList<CommandToolTemplateItem> template =
            Linked(("cmd", null), ("/c", null), ("echo", null), ("--user={user}:{pass}", null));

        Assert.Equal(["cmd", "/c", "echo", "--user=alice:{pass}"], Argv(template, [UserParameter, PasswordParameter], Given(("user", "alice"))));
    }

    [Fact(DisplayName = "展开铺开配置列表项并在空时省略")]
    public void ExpandSpreadsConfiguredListItemAndOmitsWhenEmpty()
    {
        IReadOnlyList<CommandToolTemplateItem> template =
            Linked(("cmd", null), ("/c", null), ("echo", null), ("{files}", IsGiven("files")));

        Assert.Equal(["cmd", "/c", "echo"], Argv(template, [FileParameter], Given(("files", Array.Empty<string>()))));
        Assert.Equal(["cmd", "/c", "echo", "一", "二"], Argv(template, [FileParameter], Given(("files", ListValues))));
    }

    [Fact(DisplayName = "展开拒绝没有程序的定义")]
    public void ExpandRejectsDefinitionWithoutProgram()
    {
        Assert.Equal("模板展开后没有任何可执行的程序。", Rejected([], [], Given()));
    }

    [Fact(DisplayName = "展开在参数之前替换路径变量")]
    public void ExpandReplacesPathVariablesBeforeParameters()
    {
        CommandToolDefinition definition = new(
            new ToolPath("Build"),
            "说明",
            [],
            [new("{root}/src", null)],
            null,
            5,
            200,
            ["root"]);

        ErrorOr<IReadOnlyList<string>> argv = definition.CommandLine(
            CommandToolInput.FromValues(Given()),
            new Dictionary<string, string> { ["root"] = "D:/task" });

        Assert.False(argv.IsError);
        Assert.Equal(["D:/task/src"], argv.Value);
    }

    [Fact(DisplayName = "展开按值重复内嵌列表项")]
    public void ExpandRepeatsEmbeddedListItemPerValue()
    {
        IReadOnlyList<CommandToolTemplateItem> template =
            Linked(("cmd", null), ("--files={files}", null));

        Assert.Equal(
            ["cmd", "--files=a", "--files=b"],
            Argv(template, [FileParameter], Given(("files", EmbeddedListValues))));
    }

    [Fact(DisplayName = "展开按顺序重复前缀与后缀")]
    public void ExpandRepeatsPrefixAndSuffixInOrder()
    {
        IReadOnlyList<CommandToolTemplateItem> template =
            Linked(("cmd", null), ("--file={files}:v1", null));

        Assert.Equal(
            ["cmd", "--file=a:v1", "--file=b:v1"],
            Argv(template, [FileParameter], Given(("files", EmbeddedListValues))));
    }

    [Fact(DisplayName = "展开省略空的可选内嵌列表")]
    public void ExpandOmitsEmptyOptionalEmbeddedList()
    {
        IReadOnlyList<CommandToolTemplateItem> template =
            Linked(("cmd", null), ("--files={files}", null));

        Assert.Equal(["cmd"], Argv(template, [FileParameter], Given(("files", Array.Empty<string>()))));
    }

    [Fact(DisplayName = "展开拒绝空的必填内嵌列表")]
    public void ExpandRejectsRequiredEmptyEmbeddedList()
    {
        IReadOnlyList<CommandToolTemplateItem> template =
            Linked(("cmd", null), ("--files={files}", null));

        Assert.Equal(
            "缺少参数 files。",
            Rejected(template, [RequiredFileParameter], Given(("files", Array.Empty<string>()))));
    }

    [Fact(DisplayName = "展开按下标配对多个列表")]
    public void ExpandPairsMultipleListsByIndex()
    {
        IReadOnlyList<CommandToolTemplateItem> template =
            Linked(("cmd", null), ("{files}:{others}", null));

        Assert.Equal(
            ["cmd", "一:x", "二:y"],
            Argv(template, [FileParameter, OthersParameter], Given(("files", ListValues), ("others", OtherListValues))));
    }

    [Fact(DisplayName = "展开拒绝长度不等的列表")]
    public void ExpandRejectsUnequalListLengths()
    {
        IReadOnlyList<CommandToolTemplateItem> template =
            Linked(("cmd", null), ("{files}:{others}", null));

        Assert.Equal(
            "列表参数 files 与 others 的元素数量必须一致。",
            Rejected(template, [FileParameter, OthersParameter], Given(("files", ListValues), ("others", ShortOtherListValues))));
    }

    [Fact(DisplayName = "展开在所有可选列表为空时省略项")]
    public void ExpandOmitsItemWhenAllOptionalListsAreEmpty()
    {
        IReadOnlyList<CommandToolTemplateItem> template =
            Linked(("cmd", null), ("{files}:{others}", null));

        Assert.Equal(
            ["cmd"],
            Argv(template, [FileParameter, OthersParameter],
                Given(("files", Array.Empty<string>()), ("others", Array.Empty<string>()))));
    }

    [Fact(DisplayName = "展开拒绝多个列表中的空必填列表")]
    public void ExpandRejectsRequiredEmptyListAmongMultiple()
    {
        IReadOnlyList<CommandToolTemplateItem> template =
            Linked(("cmd", null), ("{files}:{others}", null));

        Assert.Equal(
            "缺少参数 files。",
            Rejected(template, [RequiredFileParameter, OthersParameter],
                Given(("files", Array.Empty<string>()), ("others", ShortOtherListValues))));
    }

    [Fact(DisplayName = "展开用单值重复同一列表参数")]
    public void ExpandRepeatsSameListParameterWithOneValue()
    {
        IReadOnlyList<CommandToolTemplateItem> template =
            Linked(("cmd", null), ("{files}:{files}", null));

        Assert.Equal(
            ["cmd", "一:一", "二:二"],
            Argv(template, [FileParameter], Given(("files", ListValues))));
    }

    [Fact(DisplayName = "展开拒绝列表项中缺失的可选标量")]
    public void ExpandRejectsMissingOptionalScalarInListItem()
    {
        IReadOnlyList<CommandToolTemplateItem> template =
            Linked(("cmd", null), ("--user={files}:{role}", null));

        Assert.Contains(
            "参数 role 缺失",
            Rejected(template, [FileParameter, RoleParameter], Given(("files", ListValues))),
            StringComparison.Ordinal);
    }

    [Fact(DisplayName = "展开把标量应用到每个内嵌列表值")]
    public void ExpandAppliesScalarToEachEmbeddedListValue()
    {
        IReadOnlyList<CommandToolTemplateItem> template =
            Linked(("cmd", null), ("--user={files}:{role}", null));

        Assert.Equal(
            ["cmd", "--user=一:admin", "--user=二:admin"],
            Argv(template, [FileParameter, RoleParameter], Given(("files", ListValues), ("role", "admin"))));
    }

    [Fact(DisplayName = "展开不重新扫描替换值")]
    public void ExpandDoesNotRescanReplacementValues()
    {
        IReadOnlyList<CommandToolTemplateItem> template =
            Linked(("cmd", null), ("--x={text}:{role}", null));

        Assert.Equal(
            ["cmd", "--x={role}:v"],
            Argv(template, [TextParameter, RoleParameter], Given(("text", "{role}"), ("role", "v"))));
    }

    [Fact(DisplayName = "展开拒绝以短横线开头的裸值")]
    public void ExpandRejectsBareValueStartingWithDash()
    {
        IReadOnlyList<CommandToolTemplateItem> template = [new("{name}", null)];

        Assert.Equal(
            "参数 name 的值不能以 - 开头。",
            Rejected(template, [NameParameter], Given(("name", "--help"))));
    }

    [Fact(DisplayName = "展开接受不带短横线的裸值")]
    public void ExpandAcceptsBareValueWithoutDash()
    {
        IReadOnlyList<CommandToolTemplateItem> template = [new("{name}", null)];

        Assert.Equal(
            ["HEAD~1"],
            Argv(template, [NameParameter], Given(("name", "HEAD~1"))));
    }

    [Fact(DisplayName = "展开拒绝以短横线开头的列表值")]
    public void ExpandRejectsListValuesStartingWithDash()
    {
        IReadOnlyList<CommandToolTemplateItem> template = [new("{files}", null)];

        Assert.Equal(
            "参数 files 的值不能以 - 开头。",
            Rejected(template, [FileParameter], Given(("files", DashLeadingValues))));
    }

    [Fact(DisplayName = "展开拒绝终止符之后的短横线值")]
    public void ExpandRejectsDashValueAfterTerminator()
    {
        IReadOnlyList<CommandToolTemplateItem> template = [new("--", null), new("{name}", null)];

        Assert.Equal(
            "参数 name 的值不能以 - 开头。",
            Rejected(template, [NameParameter], Given(("name", "-a.txt"))));
    }

    [Fact(DisplayName = "展开在参数允许时接受终止符之后的短横线值")]
    public void ExpandAcceptsDashValueAfterTerminatorWhenParameterAllowsIt()
    {
        IReadOnlyList<CommandToolTemplateItem> template = [new("--", null), new("{name}", null)];

        Assert.Equal(
            ["--", "-a.txt"],
            Argv(template, [AllowedNameParameter], Given(("name", "-a.txt"))));
    }

    [Fact(DisplayName = "展开拒绝以短横线开头的内嵌值")]
    public void ExpandRejectsEmbeddedValueStartingWithDash()
    {
        IReadOnlyList<CommandToolTemplateItem> template = [new("--name={name}", null)];

        Assert.Equal(
            "参数 name 的值不能以 - 开头。",
            Rejected(template, [NameParameter], Given(("name", "--help"))));
    }

    [Fact(DisplayName = "展开在参数允许时接受内嵌短横线值")]
    public void ExpandAcceptsEmbeddedDashValueWhenParameterAllowsIt()
    {
        IReadOnlyList<CommandToolTemplateItem> template = [new("--name={name}", null)];

        Assert.Equal(
            ["--name=--help"],
            Argv(template, [AllowedNameParameter], Given(("name", "--help"))));
    }

    [Fact(DisplayName = "展开在参数允许时接受列表短横线值")]
    public void ExpandAcceptsListDashValueWhenParameterAllowsIt()
    {
        IReadOnlyList<CommandToolTemplateItem> template = [new("{files}", null)];

        Assert.Equal(
            ["a", "-b"],
            Argv(template, [AllowedFileParameter], Given(("files", DashLeadingValues))));
    }

    [Fact(DisplayName = "展开拒绝关联选项之后的短横线值")]
    public void ExpandRejectsDashValueAfterLinkedOption()
    {
        IReadOnlyList<CommandToolTemplateItem> template = [new("--name", IsGiven("name")), new("{name}", null)];

        Assert.Equal(
            "参数 name 的值不能以 - 开头。",
            Rejected(template, [NameParameter], Given(("name", "--help"))));
    }

    [Fact(DisplayName = "展开拒绝未关联选项之后的值")]
    public void ExpandRejectsValueAfterUnlinkedOption()
    {
        IReadOnlyList<CommandToolTemplateItem> template = [new("--name", null), new("{name}", null)];

        Assert.Equal(
            "参数 name 的值不能以 - 开头。",
            Rejected(template, [NameParameter], Given(("name", "--help"))));
    }

    [Fact(DisplayName = "展开不检查路径变量值")]
    public void ExpandDoesNotCheckPathVariableValues()
    {
        CommandToolDefinition definition = new(
            new ToolPath("Execution"),
            "说明",
            [],
            [new("{root}/src", null)],
            null,
            5,
            200,
            ["root"]);

        ErrorOr<IReadOnlyList<string>> argv = definition.CommandLine(
            CommandToolInput.FromValues(Given()),
            new Dictionary<string, string> { ["root"] = "-root" });

        Assert.False(argv.IsError);
        Assert.Equal(["-root/src"], argv.Value);
    }

    /// <summary>展开得到命令行，被拒时用例失败。</summary>
    private static IReadOnlyList<string> Argv(IReadOnlyList<CommandToolTemplateItem> template, IReadOnlyList<CommandToolParameter> parameters, Dictionary<string, object?> values)
    {
        ErrorOr<IReadOnlyList<string>> argv = Expand(template, parameters, values);

        Assert.False(argv.IsError);

        return argv.Value;
    }

    /// <summary>展开被拒的错误文本，未拒绝时用例失败。</summary>
    private static string Rejected(IReadOnlyList<CommandToolTemplateItem> template, IReadOnlyList<CommandToolParameter> parameters, Dictionary<string, object?> values)
    {
        ErrorOr<IReadOnlyList<string>> argv = Expand(template, parameters, values);

        argv.AssertErrorCode(ToolErrorCodes.Argument);

        return argv.FirstError.Description;
    }

    /// <summary>调用命令面的展开，只组装命令行，不起进程。</summary>
    private static ErrorOr<IReadOnlyList<string>> Expand(IReadOnlyList<CommandToolTemplateItem> template, IReadOnlyList<CommandToolParameter> parameters, Dictionary<string, object?> values) =>
        Definition(template, parameters).CommandLine(CommandToolInput.FromValues(values));

    /// <summary>测试用的命令定义，执行目录、超时与输出上限取固定值。</summary>
    private static CommandToolDefinition Definition(IReadOnlyList<CommandToolTemplateItem> template, IReadOnlyList<CommandToolParameter> parameters) =>
        new(new ToolPath("Execution"), "说明", parameters, template, null, 5, 200);

    /// <summary>模板项：文字，无关联参数。</summary>
    private static IReadOnlyList<CommandToolTemplateItem> Texts(IEnumerable<string> texts) =>
        [.. texts.Select(text => new CommandToolTemplateItem(text, null))];

    /// <summary>模板项：文字与出现条件。</summary>
    private static IReadOnlyList<CommandToolTemplateItem> Linked(params (string Text, ICommandToolCondition? When)[] items) =>
        [.. items.Select(item => new CommandToolTemplateItem(item.Text, item.When))];

    /// <summary>条件：参数未给出。</summary>
    private static CommandToolPresenceCondition IsMissing(string name) =>
        CommandToolPresenceCondition.Missing(new ToolName(name));

    /// <summary>条件：参数已给出。</summary>
    private static CommandToolPresenceCondition IsGiven(string name) =>
        CommandToolPresenceCondition.Given(new ToolName(name));

    /// <summary>条件：布尔参数为真。</summary>
    private static CommandToolFlagCondition IsTrue(string name) =>
        CommandToolFlagCondition.IsTrue(new ToolName(name));

    /// <summary>条件：布尔参数为假。</summary>
    private static CommandToolFlagCondition IsFalse(string name) =>
        CommandToolFlagCondition.IsFalse(new ToolName(name));

    /// <summary>条件：全部子条件成立。</summary>
    private static CommandToolAllCondition All(params ICommandToolCondition[] conditions) =>
        new(conditions);

    /// <summary>条件：任一子条件成立。</summary>
    private static CommandToolAnyCondition Any(params ICommandToolCondition[] conditions) =>
        new(conditions);

    /// <summary>条件：子条件不成立。</summary>
    private static CommandToolNotCondition Not(ICommandToolCondition condition) =>
        new(condition);

    /// <summary>一次调用的实参。</summary>
    private static Dictionary<string, object?> Given(params (string Name, object? Value)[] values) =>
        values.ToDictionary(value => value.Name, value => value.Value);

    private static readonly CommandToolParameter FileParameter = CommandToolParameter.TextList(new ToolName("files"), "文件列表");
    private static readonly CommandToolParameter RequiredFileParameter = CommandToolParameter.TextList(new ToolName("files"), "文件列表", required: true);
    private static readonly CommandToolParameter TextParameter = CommandToolParameter.Text(new ToolName("text"), "文本", required: true);
    private static readonly CommandToolParameter TokenParameter = CommandToolParameter.Text(new ToolName("token"), "令牌");
    private static readonly CommandToolParameter RequiredTokenParameter = CommandToolParameter.Text(new ToolName("token"), "令牌", required: true);
    private static readonly CommandToolParameter RoleParameter = CommandToolParameter.Text(new ToolName("role"), "角色");
    private static readonly CommandToolParameter OthersParameter = CommandToolParameter.TextList(new ToolName("others"), "另一个列表");
    private static readonly CommandToolParameter NameParameter = CommandToolParameter.Text(new ToolName("name"), "名字");
    private static readonly CommandToolParameter UserParameter = CommandToolParameter.Text(new ToolName("user"), "用户");
    private static readonly CommandToolParameter PasswordParameter = CommandToolParameter.Text(new ToolName("pass"), "口令");
    private static readonly CommandToolParameter StagedParameter = CommandToolParameter.Flag(new ToolName("staged"), "开关", defaultFlag: false);
    private static readonly CommandToolParameter ForceParameter = CommandToolParameter.Flag(new ToolName("force"), "强制开关", defaultFlag: false);
    private static readonly CommandToolParameter AllowedNameParameter = CommandToolParameter.Text(new ToolName("name"), "名字", allowLeadingDash: true);
    private static readonly CommandToolParameter AllowedFileParameter = CommandToolParameter.TextList(new ToolName("files"), "文件列表", allowLeadingDash: true);
    private static readonly string[] ListValues = ["一", "二"];
    private static readonly string[] EmbeddedListValues = ["a", "b"];
    private static readonly string[] DashLeadingValues = ["a", "-b"];
    private static readonly string[] OtherListValues = ["x", "y"];
    private static readonly string[] ShortOtherListValues = ["x"];
}
