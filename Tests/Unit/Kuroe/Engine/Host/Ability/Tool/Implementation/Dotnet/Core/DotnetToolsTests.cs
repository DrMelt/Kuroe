using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Host.Ability.Tool.Implementation.Command;
using Kuroe.Host.Ability.Tool.Implementation.Command.Contract;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.Dotnet.Tests;

/// <summary>内置 dotnet 工具面：命令定义的路径、模板与参数，以及各自展开出的命令行。全程不起进程。</summary>
public sealed class DotnetToolsTests
{
    [Fact(DisplayName = "定义覆盖读取与写入两组")]
    public void DefinitionsCoverReadAndWriteGroups()
    {
        Assert.Equal(
            [
                "dotnet/read/Info",
                "dotnet/read/ListSdks",
                "dotnet/read/ListPackages",
                "dotnet/read/NugetSources",
                "dotnet/read/VerifyFormat",
                "dotnet/write/Build",
                "dotnet/write/Test",
                "dotnet/write/TestMtp",
                "dotnet/write/Run",
                "dotnet/write/Restore",
                "dotnet/write/Format",
                "dotnet/write/Publish",
                "dotnet/write/AddPackage",
            ],
            DotnetTools.Definitions.Select(definition => definition.Definition.Path.Value));
    }

    [Fact(DisplayName = "dotnet 模板声明预期的命令行")]
    public void TemplatesDeclareTheExpectedCommandLines()
    {
        Assert.Equal(
            [new("dotnet", null), new("--info", null)],
            Template("dotnet/read/Info"));

        Assert.Equal(
            [new("dotnet", null), new("--list-sdks", null)],
            Template("dotnet/read/ListSdks"));

        Assert.Equal(
            [new("dotnet", null), new("list", null), new("{project}", null), new("package", null), TrueItem("--outdated", "outdated")],
            Template("dotnet/read/ListPackages"));

        Assert.Equal(
            [new("dotnet", null), new("nuget", null), new("list", null), new("source", null)],
            Template("dotnet/read/NugetSources"));

        Assert.Equal(
            [
                new("dotnet", null),
                new("build", null),
                new("{project}", null),
                GivenItem("--configuration", "configuration"),
                new("{configuration}", null),
                new("--verbosity", null),
                new("quiet", null),
                new("--nologo", null),
            ],
            Template("dotnet/write/Build"));

        Assert.Equal(
            [
                new("dotnet", null),
                new("test", null),
                new("{project}", null),
                GivenItem("--filter", "filter"),
                new("{filter}", null),
                new("--verbosity", null),
                new("quiet", null),
            ],
            Template("dotnet/write/Test"));

        Assert.Equal(
            [
                new("dotnet", null),
                new("test", null),
                GivenItem("--project", "project"),
                new("{project}", null),
                GivenItem("--solution", "solution"),
                new("{solution}", null),
                TrueItem("--results-directory-layout", "coverage"),
                TrueItem("per-module", "coverage"),
                new("--ignore-exit-code", null),
                new("8", null),
                new("--verbosity", null),
                new("quiet", null),
                new("--", null),
                new("--report-trx", null),
                TrueItem("--coverage", "coverage"),
                TrueItem("--coverage-output-format", "coverage"),
                TrueItem("cobertura", "coverage"),
                TrueItem("--coverage-output", "coverage"),
                TrueItem("coverage.cobertura.xml", "coverage"),
            ],
            Template("dotnet/write/TestMtp"));

        Assert.Equal(
            [
                new("dotnet", null),
                new("run", null),
                GivenItem("--project", "project"),
                new("{project}", null),
                GivenItem("--", "arguments"),
                new("{arguments}", null),
            ],
            Template("dotnet/write/Run"));

        Assert.Equal(
            [new("dotnet", null), new("restore", null), new("{project}", null), new("--nologo", null)],
            Template("dotnet/write/Restore"));

        Assert.Equal(
            [
                new("dotnet", null),
                new("format", null),
                new("{project}", null),
                GivenItem("--severity", "severity"),
                new("{severity}", null),
            ],
            Template("dotnet/write/Format"));

        Assert.Equal(
            [
                new("dotnet", null),
                new("format", null),
                new("{project}", null),
                GivenItem("--severity", "severity"),
                new("{severity}", null),
                new("--verify-no-changes", null),
            ],
            Template("dotnet/read/VerifyFormat"));

        Assert.Equal(
            [
                new("dotnet", null),
                new("publish", null),
                new("{project}", null),
                GivenItem("--configuration", "configuration"),
                new("{configuration}", null),
                new("--nologo", null),
            ],
            Template("dotnet/write/Publish"));

        Assert.Equal(
            [
                new("dotnet", null),
                new("add", null),
                new("{project}", null),
                new("package", null),
                new("{package}", null),
                GivenItem("--version", "version"),
                new("{version}", null),
            ],
            Template("dotnet/write/AddPackage"));
    }

    [Fact(DisplayName = "每个函数把返回文本限制在八千字符")]
    public void EveryFunctionCapsReturnedTextAt8000Characters()
    {
        Assert.All(DotnetTools.Definitions, definition => Assert.Equal(8000, definition.OutputLimit));
    }

    [Fact(DisplayName = "dotnet 读取在无参数时展开为固定命令行")]
    public void ReadWithoutArgumentsExpandsToFixedCommandLines()
    {
        Assert.Equal(["dotnet", "--info"], Argv("dotnet/read/Info", Given()));
        Assert.Equal(["dotnet", "--list-sdks"], Argv("dotnet/read/ListSdks", Given()));
        Assert.Equal(["dotnet", "nuget", "list", "source"], Argv("dotnet/read/NugetSources", Given()));
    }

    [Fact(DisplayName = "列出包携带项目与过期选项")]
    public void ListPackagesCarriesProjectAndOutdated()
    {
        Assert.Equal(["dotnet", "list", "package"], Argv("dotnet/read/ListPackages", Given()));
        Assert.Equal(["dotnet", "list", "src/App", "package"], Argv("dotnet/read/ListPackages", Given(("project", "src/App"))));
        Assert.Equal(
            ["dotnet", "list", "package", "--outdated"],
            Argv("dotnet/read/ListPackages", Given(("outdated", true))));
        Assert.Equal(
            ["dotnet", "list", "src/App", "package", "--outdated"],
            Argv("dotnet/read/ListPackages", Given(("project", "src/App"), ("outdated", true))));
        Assert.Equal(
            ["dotnet", "list", "src/App", "package"],
            Argv("dotnet/read/ListPackages", Given(("project", "src/App"), ("outdated", false))));
    }

    [Fact(DisplayName = "构建携带项目与配置")]
    public void BuildCarriesProjectAndConfiguration()
    {
        Assert.Equal(["dotnet", "build", "--verbosity", "quiet", "--nologo"], Argv("dotnet/write/Build", Given()));
        Assert.Equal(
            ["dotnet", "build", "src/App", "--verbosity", "quiet", "--nologo"],
            Argv("dotnet/write/Build", Given(("project", "src/App"))));
        Assert.Equal(
            ["dotnet", "build", "src/App", "--configuration", "Release", "--verbosity", "quiet", "--nologo"],
            Argv("dotnet/write/Build", Given(("project", "src/App"), ("configuration", "Release"))));
        Assert.Equal(
            ["dotnet", "build", "--configuration", "Release", "--verbosity", "quiet", "--nologo"],
            Argv("dotnet/write/Build", Given(("configuration", "Release"))));
    }

    [Fact(DisplayName = "测试携带项目与过滤条件")]
    public void TestCarriesProjectAndFilter()
    {
        Assert.Equal(["dotnet", "test", "--verbosity", "quiet"], Argv("dotnet/write/Test", Given()));
        Assert.Equal(
            ["dotnet", "test", "Tests/Kuroe.Tests", "--filter", "FullyQualifiedName~Kuroe", "--verbosity", "quiet"],
            Argv("dotnet/write/Test", Given(("project", "Tests/Kuroe.Tests"), ("filter", "FullyQualifiedName~Kuroe"))));
    }

    [Fact(DisplayName = "MTP 测试携带项目或解决方案并报告 TRX")]
    public void TestMtpCarriesProjectOrSolutionAndReportsTrx()
    {
        Assert.Equal(
            ["dotnet", "test", "--ignore-exit-code", "8", "--verbosity", "quiet", "--", "--report-trx"],
            Argv("dotnet/write/TestMtp", Given()));
        Assert.Equal(
            ["dotnet", "test", "--project", "Tests/Kuroe.Tests", "--ignore-exit-code", "8", "--verbosity", "quiet", "--", "--report-trx"],
            Argv("dotnet/write/TestMtp", Given(("project", "Tests/Kuroe.Tests"))));
        Assert.Equal(
            ["dotnet", "test", "--solution", "Kuroe.slnx", "--ignore-exit-code", "8", "--verbosity", "quiet", "--", "--report-trx"],
            Argv("dotnet/write/TestMtp", Given(("solution", "Kuroe.slnx"))));
    }

    [Fact(DisplayName = "MTP 测试按覆盖率开关采集固定格式的报告")]
    public void TestMtpCollectsFixedFormatCoverageWhenAsked()
    {
        Assert.Equal(
            [
                "dotnet",
                "test",
                "--results-directory-layout",
                "per-module",
                "--ignore-exit-code",
                "8",
                "--verbosity",
                "quiet",
                "--",
                "--report-trx",
                "--coverage",
                "--coverage-output-format",
                "cobertura",
                "--coverage-output",
                "coverage.cobertura.xml",
            ],
            Argv("dotnet/write/TestMtp", Given(("coverage", true))));
        Assert.Equal(
            [
                "dotnet",
                "test",
                "--project",
                "Tests/Kuroe.Tests",
                "--results-directory-layout",
                "per-module",
                "--ignore-exit-code",
                "8",
                "--verbosity",
                "quiet",
                "--",
                "--report-trx",
                "--coverage",
                "--coverage-output-format",
                "cobertura",
                "--coverage-output",
                "coverage.cobertura.xml",
            ],
            Argv("dotnet/write/TestMtp", Given(("project", "Tests/Kuroe.Tests"), ("coverage", true))));
        Assert.Equal(
            ["dotnet", "test", "--ignore-exit-code", "8", "--verbosity", "quiet", "--", "--report-trx"],
            Argv("dotnet/write/TestMtp", Given(("coverage", false))));
    }

    [Fact(DisplayName = "MTP 测试拒绝项目与解决方案同时使用")]
    public void TestMtpRejectsProjectAndSolutionTogether()
    {
        CommandToolDefinition definition = Definition("dotnet/write/TestMtp");
        ErrorOr<IReadOnlyList<string>> both = definition.CommandLine(
            CommandToolInput.FromValues(Given(("project", "Tests/Kuroe.Tests"), ("solution", "Kuroe.slnx"))));

        both.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Equal("参数 project、solution 只能给出一个。", both.FirstError.Description);
        Assert.Equal(
            [new ToolName("project"), new ToolName("solution")],
            Assert.Single(definition.ParameterGroups).Parameters);
    }

    private static readonly string[] RunArguments = ["-d", "D:/work"];

    [Fact(DisplayName = "运行携带项目与应用参数")]
    public void RunCarriesProject()
    {
        Assert.Equal(["dotnet", "run"], Argv("dotnet/write/Run", Given()));
        Assert.Equal(
            ["dotnet", "run", "--project", "Source/Kuroe/Entry/Console"],
            Argv("dotnet/write/Run", Given(("project", "Source/Kuroe/Entry/Console"))));
        Assert.Equal(
            ["dotnet", "run", "--project", "Source/Kuroe/Entry/Console", "--", "-d", "D:/work"],
            Argv("dotnet/write/Run", Given(
                ("project", "Source/Kuroe/Entry/Console"),
                ("arguments", RunArguments))));
        Assert.Equal(
            ["dotnet", "run", "--", "serve"],
            Argv("dotnet/write/Run", Given(("arguments", "serve"))));
    }

    [Fact(DisplayName = "还原格式化与发布携带各自实参")]
    public void RestoreFormatAndPublishCarryTheirArguments()
    {
        Assert.Equal(["dotnet", "restore", "--nologo"], Argv("dotnet/write/Restore", Given()));
        Assert.Equal(["dotnet", "restore", "Kuroe.slnx", "--nologo"], Argv("dotnet/write/Restore", Given(("project", "Kuroe.slnx"))));

        Assert.Equal(["dotnet", "format"], Argv("dotnet/write/Format", Given()));
        Assert.Equal(["dotnet", "format", "Source/Kuroe"], Argv("dotnet/write/Format", Given(("project", "Source/Kuroe"))));
        Assert.Equal(
            ["dotnet", "format", "--severity", "info"],
            Argv("dotnet/write/Format", Given(("severity", "info"))));
        Assert.Equal(
            ["dotnet", "format", "Source/Kuroe", "--severity", "warn"],
            Argv("dotnet/write/Format", Given(("project", "Source/Kuroe"), ("severity", "warn"))));

        Assert.Equal(["dotnet", "publish", "--nologo"], Argv("dotnet/write/Publish", Given()));
        Assert.Equal(
            ["dotnet", "publish", "Source/Kuroe/Entry/Console", "--configuration", "Release", "--nologo"],
            Argv("dotnet/write/Publish", Given(("project", "Source/Kuroe/Entry/Console"), ("configuration", "Release"))));
    }

    [Fact(DisplayName = "验证格式化只检查不修改")]
    public void VerifyFormatChecksWithoutChanges()
    {
        Assert.Equal(
            ["dotnet", "format", "--verify-no-changes"],
            Argv("dotnet/read/VerifyFormat", Given()));
        Assert.Equal(
            ["dotnet", "format", "Source/Kuroe", "--verify-no-changes"],
            Argv("dotnet/read/VerifyFormat", Given(("project", "Source/Kuroe"))));
        Assert.Equal(
            ["dotnet", "format", "--severity", "info", "--verify-no-changes"],
            Argv("dotnet/read/VerifyFormat", Given(("severity", "info"))));
        Assert.Equal(
            ["dotnet", "format", "Source/Kuroe", "--severity", "error", "--verify-no-changes"],
            Argv("dotnet/read/VerifyFormat", Given(("project", "Source/Kuroe"), ("severity", "error"))));
    }

    [Fact(DisplayName = "添加包携带包名与可选版本")]
    public void AddPackageCarriesPackageAndOptionalVersion()
    {
        Assert.Equal(
            ["dotnet", "add", "Source/Kuroe/Entry/Console", "package", "Serilog"],
            Argv("dotnet/write/AddPackage", Given(("project", "Source/Kuroe/Entry/Console"), ("package", "Serilog"))));
        Assert.Equal(
            ["dotnet", "add", "package", "Serilog", "--version", "4.0.0"],
            Argv("dotnet/write/AddPackage", Given(("package", "Serilog"), ("version", "4.0.0"))));
        Assert.Equal("缺少参数 package。", Rejected("dotnet/write/AddPackage", Given(("project", "Source/Kuroe/Entry/Console"))));
    }

    [Fact(DisplayName = "以短横线开头的值被拒绝")]
    public void ValuesStartingWithDashAreRejected()
    {
        Assert.Equal(
            "参数 project 的值不能以 - 开头。",
            Rejected("dotnet/write/Build", Given(("project", "-x"))));
        Assert.Equal(
            "参数 package 的值不能以 - 开头。",
            Rejected("dotnet/write/AddPackage", Given(("package", "-x"))));
        Assert.Equal(
            "参数 configuration 的值不能以 - 开头。",
            Rejected("dotnet/write/Build", Given(("configuration", "-x"))));
        Assert.Equal(
            "参数 project 的值不能以 - 开头。",
            Rejected("dotnet/write/TestMtp", Given(("project", "-x"))));
        Assert.All(
            DotnetTools.Definitions.SelectMany(definition => definition.Parameters)
                .Where(parameter => parameter.Name.Value != "arguments"),
            parameter => Assert.False(parameter.AllowLeadingDash));
        Assert.True(Parameter(Definition("dotnet/write/Run"), "arguments").AllowLeadingDash);
    }

    [Fact(DisplayName = "dotnet 参数声明开关列表与必填值")]
    public void ParametersDeclareSwitchesListsAndRequiredValues()
    {
        CommandToolDefinition listPackages = Definition("dotnet/read/ListPackages");

        Assert.True(Parameter(listPackages, "outdated").IsFlag);
        Assert.False(Parameter(listPackages, "project").Required);

        CommandToolDefinition build = Definition("dotnet/write/Build");

        Assert.False(Parameter(build, "project").Required);
        Assert.False(Parameter(build, "configuration").Required);

        CommandToolDefinition run = Definition("dotnet/write/Run");

        Assert.Equal([new ToolName("project"), new ToolName("arguments")], run.Parameters.Select(parameter => parameter.Name));
        Assert.True(Parameter(run, "arguments").IsList);
        Assert.False(Parameter(run, "arguments").Required);

        CommandToolDefinition addPackage = Definition("dotnet/write/AddPackage");

        Assert.True(Parameter(addPackage, "package").Required);
        Assert.False(Parameter(addPackage, "version").Required);

        CommandToolDefinition testMtp = Definition("dotnet/write/TestMtp");

        Assert.True(Parameter(testMtp, "coverage").IsFlag);
        Assert.False(Parameter(testMtp, "coverage").Required);
    }

    [Fact(DisplayName = "项目声明为路径参数")]
    public void ProjectIsDeclaredAsAPathParameter()
    {
        Assert.All(
            [
                "dotnet/read/ListPackages",
                "dotnet/read/VerifyFormat",
                "dotnet/write/Build",
                "dotnet/write/Test",
                "dotnet/write/TestMtp",
                "dotnet/write/Run",
                "dotnet/write/Restore",
                "dotnet/write/Format",
                "dotnet/write/Publish",
                "dotnet/write/AddPackage",
            ],
            path => Assert.True(Parameter(Definition(path), "project").IsPath));

        Assert.True(Parameter(Definition("dotnet/write/TestMtp"), "solution").IsPath);

        Assert.False(Parameter(Definition("dotnet/write/Build"), "configuration").IsPath);
        Assert.False(Parameter(Definition("dotnet/write/Test"), "filter").IsPath);
        Assert.False(Parameter(Definition("dotnet/write/AddPackage"), "package").IsPath);
        Assert.False(Parameter(Definition("dotnet/write/Format"), "severity").Required);
        Assert.False(Parameter(Definition("dotnet/read/VerifyFormat"), "severity").Required);
    }

    [Fact(DisplayName = "dotnet 工具携带全部定义")]
    public void ToolsCarryEveryDefinition()
    {
        IReadOnlyList<ToolFunction> functions =
        [
            .. DotnetTools.Definitions.Select(definition =>
                new CommandTool(definition, FixedTestRoot.Of("dotnet-tools-tests")).Function),
        ];

        Assert.Equal(DotnetTools.Definitions.Count, functions.Count);
        Assert.All(
            functions.Zip(DotnetTools.Definitions),
            pair => Assert.Equal(pair.Second.Definition.Path, pair.First.Definition.Path));
    }

    /// <summary>按完整路径取命令定义。</summary>
    private static CommandToolDefinition Definition(string path) =>
        DotnetTools.Definitions.Single(definition => definition.Definition.Path.Value == path);

    /// <summary>按名字取参数声明。</summary>
    private static CommandToolParameter Parameter(CommandToolDefinition definition, string name) =>
        definition.Parameters.Single(parameter => parameter.Name.Value == name);

    /// <summary>模板项：参数给出时出现。</summary>
    private static CommandToolTemplateItem GivenItem(string text, string parameter) =>
        new(text, CommandToolPresenceCondition.Given(new ToolName(parameter)));

    /// <summary>模板项：布尔参数为真时出现。</summary>
    private static CommandToolTemplateItem TrueItem(string text, string parameter) =>
        new(text, CommandToolFlagCondition.IsTrue(new ToolName(parameter)));

    /// <summary>按完整路径取模板。</summary>
    private static IReadOnlyList<CommandToolTemplateItem> Template(string path) => Definition(path).Template;

    /// <summary>展开得到命令行，被拒时用例失败。</summary>
    private static IReadOnlyList<string> Argv(string path, Dictionary<string, object?> values)
    {
        ErrorOr<IReadOnlyList<string>> argv = Definition(path).CommandLine(CommandToolInput.FromValues(values));

        Assert.False(argv.IsError);

        return argv.Value;
    }

    /// <summary>展开被拒的错误文本，未拒绝时用例失败。</summary>
    private static string Rejected(string path, Dictionary<string, object?> values)
    {
        ErrorOr<IReadOnlyList<string>> argv = Definition(path).CommandLine(CommandToolInput.FromValues(values));

        argv.AssertErrorCode(ToolErrorCodes.Argument);

        return argv.FirstError.Description;
    }

    /// <summary>一次调用的实参。</summary>
    private static Dictionary<string, object?> Given(params (string Name, object? Value)[] values) =>
        values.ToDictionary(value => value.Name, value => value.Value);
}
