using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Implementation.Command.Shared;

namespace Kuroe.Host.Ability.Tool.Implementation.Dotnet.Write;

/// <summary>使用 Microsoft.Testing.Platform 运行测试的命令定义。</summary>
internal static class TestMtp
{
    /// <summary>参数名：测试所在的项目。</summary>
    private const string Project = "project";

    /// <summary>参数名：测试所在的解决方案。</summary>
    private const string Solution = "solution";

    /// <summary>参数名：是否采集代码覆盖率。</summary>
    private const string Coverage = "coverage";

    /// <summary>函数定义与模板：dotnet test [--project {project}] [--solution {solution}] [--results-directory-layout per-module]
    /// --ignore-exit-code 8 --verbosity quiet -- --report-trx [--coverage --coverage-output-format cobertura --coverage-output coverage.cobertura.xml]。
    /// 项目与解决方案二选一，都不给时由 dotnet test 在路径基准目录里查找；-- 之后的选项由 dotnet test 转给各测试应用。
    /// 覆盖率报告按模块落在各自的测试结果目录，固定文件名避免多模块互相覆盖。</summary>
    internal static readonly CommandToolDefinition Definition = new(
        new ToolPath("dotnet/write/TestMtp"),
        "使用 Microsoft.Testing.Platform 运行测试。",
        [
            CommandToolParameter.Path(new ToolName(Project), "测试项目路径，与 solution 二选一，缺省在路径基准目录里查找"),
            CommandToolParameter.Path(new ToolName(Solution), "测试所在解决方案的路径，与 project 二选一，缺省在路径基准目录里查找"),
            CommandToolParameter.Flag(new ToolName(Coverage), "是否采集代码覆盖率，报告以 cobertura 格式写到每个模块的测试结果目录", defaultFlag: false),
        ],
        [
            new("dotnet", null),
            new("test", null),
            new("--project", CommandToolPresenceCondition.Given(new ToolName(Project))),
            new("{project}", null),
            new("--solution", CommandToolPresenceCondition.Given(new ToolName(Solution))),
            new("{solution}", null),
            new("--results-directory-layout", CommandToolFlagCondition.IsTrue(new ToolName(Coverage))),
            new("per-module", CommandToolFlagCondition.IsTrue(new ToolName(Coverage))),
            new("--ignore-exit-code", null),
            new("8", null),
            new("--verbosity", null),
            new("quiet", null),
            new("--", null),
            new("--report-trx", null),
            new("--coverage", CommandToolFlagCondition.IsTrue(new ToolName(Coverage))),
            new("--coverage-output-format", CommandToolFlagCondition.IsTrue(new ToolName(Coverage))),
            new("cobertura", CommandToolFlagCondition.IsTrue(new ToolName(Coverage))),
            new("--coverage-output", CommandToolFlagCondition.IsTrue(new ToolName(Coverage))),
            new("coverage.cobertura.xml", CommandToolFlagCondition.IsTrue(new ToolName(Coverage))),
        ],
        TimeoutSeconds: 600,
        OutputLimit: 8000,
        Groups: [new ToolParameterGroup([new ToolName(Project), new ToolName(Solution)])]);
}
