using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Host.Ability.Tool.Implementation.Command;
using Kuroe.Host.Ability.Tool.Implementation.Command.Contract;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.Git.Tests;

/// <summary>内置 git 工具面：十七条定义的路径、模板与参数，以及各自展开出的命令行。全程不起进程。</summary>
public sealed class GitToolsTests
{
    /// <summary>路径实参：一个文件的列表。</summary>
    private static readonly string[] OnePath = ["a.txt"];

    /// <summary>路径实参：两个文件的列表。</summary>
    private static readonly string[] TwoPaths = ["a.txt", "b.txt"];

    /// <summary>排除路径实参：一个目录。</summary>
    private static readonly string[] DocsPath = ["docs"];

    /// <summary>排除路径实参：两个目录。</summary>
    private static readonly string[] TwoExcludes = ["docs", "bin"];

    /// <summary>路径魔法形式的实参。</summary>
    private static readonly string[] MagicPaths = [":(exclude)docs"];

    [Fact(DisplayName = "定义覆盖读取写入与分支三组")]
    public void DefinitionsCoverReadWriteAndBranchGroups()
    {
        Assert.Equal(
            [
                "git/read/Status",
                "git/read/Diff",
                "git/read/Log",
                "git/read/Show",
                "git/read/Branches",
                "git/read/PreviewAdd",
                "git/read/PreviewCommit",
                "git/read/PreviewRemove",
                "git/write/Add",
                "git/write/Commit",
                "git/write/Restore",
                "git/write/Remove",
                "git/write/Clean",
                "git/write/Apply",
                "git/branch/Switch",
                "git/branch/Merge",
                "git/branch/Rebase",
            ],
            GitTools.Definitions.Select(definition => definition.Definition.Path.Value));
    }

    [Fact(DisplayName = "git 模板声明预期的命令行")]
    public void TemplatesDeclareTheExpectedCommandLines()
    {
        Assert.Equal(
            [
                new("git", null),
                new("status", null),
                new("--short", null),
                new("--branch", null),
                GivenItem("--untracked-files={untracked}", "untracked"),
                GivenItem("--", "paths"),
                new("{paths}", null),
            ],
            Template("git/read/Status"));

        Assert.Equal(
            [
                new("git", null),
                new("diff", null),
                TrueItem("--staged", "staged"),
                TrueItem("--stat", "stat"),
                TrueItem("--name-only", "nameOnly"),
                TrueItem("--name-status", "nameStatus"),
                GivenItem("--diff-filter={diffFilter}", "diffFilter"),
                new("{revision}", null),
                new("--", null),
                new("{paths}", null),
                new(":(exclude){excludePaths}", null),
            ],
            Template("git/read/Diff"));

        Assert.Equal(
            [
                new("git", null),
                new("log", null),
                new("--oneline", null),
                new("--decorate", null),
                GivenItem("--max-count={count}", "count"),
                GivenItem("--author={author}", "author"),
                GivenItem("--grep={grep}", "grep"),
                GivenItem("--since={since}", "since"),
                GivenItem("--until={until}", "until"),
                TrueItem("--stat", "stat"),
                TrueItem("--first-parent", "firstParent"),
                new("{revision}", null),
                new("--", null),
                new("{paths}", null),
                new(":(exclude){excludePaths}", null),
            ],
            Template("git/read/Log"));

        Assert.Equal(
            [
                new("git", null),
                new("show", null),
                TrueItem("--stat", "stat"),
                TrueItem("--first-parent", "firstParent"),
                new("{revision}", null),
                GivenItem("--", "paths"),
                new("{paths}", null),
            ],
            Template("git/read/Show"));

        Assert.Equal(
            [
                new("git", null),
                new("branch", null),
                new("--all", null),
                new("--verbose", null),
                new("--list", null),
                new("{pattern}", null),
            ],
            Template("git/read/Branches"));

        Assert.Equal(
            [
                new("git", null),
                new("add", null),
                new("--dry-run", null),
                new("--", null),
                new("{paths}", null),
                new(":(exclude){excludePaths}", null),
            ],
            Template("git/read/PreviewAdd"));

        Assert.Equal(
            [
                new("git", null),
                new("commit", null),
                new("--dry-run", null),
                new("--short", null),
                new("--branch", null),
                GivenItem("--", "paths"),
                new("{paths}", null),
                GivenItem(":(exclude){excludePaths}", "paths"),
            ],
            Template("git/read/PreviewCommit"));

        Assert.Equal(
            [
                new("git", null),
                new("rm", null),
                new("-r", null),
                new("--dry-run", null),
                TrueItem("--cached", "cached"),
                new("--", null),
                new("{paths}", null),
                new(":(exclude){excludePaths}", null),
            ],
            Template("git/read/PreviewRemove"));

        Assert.Equal(
            [
                new("git", null),
                new("add", null),
                new("--", null),
                new("{paths}", null),
                new(":(exclude){excludePaths}", null),
            ],
            Template("git/write/Add"));

        Assert.Equal(
            [
                new("git", null),
                new("commit", null),
                GivenItem("-m", "message"),
                new("{message}", null),
                GivenItem("--", "paths"),
                new("{paths}", null),
                GivenItem(":(exclude){excludePaths}", "paths"),
            ],
            Template("git/write/Commit"));

        Assert.Equal(
            [new("git", null), new("switch", null), TrueItem("-c", "create"), new("{branch}", null)],
            Template("git/branch/Switch"));

        Assert.Equal(
            [
                new("git", null),
                new("restore", null),
                TrueItem("--staged", "staged"),
                new("--", null),
                new("{paths}", null),
                new(":(exclude){excludePaths}", null),
            ],
            Template("git/write/Restore"));

        Assert.Equal(
            [
                new("git", null),
                new("rm", null),
                new("-r", null),
                TrueItem("--cached", "cached"),
                new("--", null),
                new("{paths}", null),
                new(":(exclude){excludePaths}", null),
            ],
            Template("git/write/Remove"));

        Assert.Equal(
            [
                new("git", null),
                new("clean", null),
                new("-d", null),
                TrueItem("--dry-run", "dryRun"),
                TrueItem("--force", "force"),
                new("--", null),
                new("{paths}", null),
            ],
            Template("git/write/Clean"));

        Assert.Equal(
            [
                new("git", null),
                new("apply", null),
                TrueItem("--check", "check"),
                TrueItem("--stat", "stat"),
                TrueItem("--reverse", "reverse"),
                new("{patch}", null),
            ],
            Template("git/write/Apply"));

        Assert.Equal(
            [
                new("git", null),
                new("-c", null),
                new("core.editor=:", null),
                new("merge", null),
                TrueItem("--ff-only", "fastForwardOnly"),
                TrueItem("--no-ff", "noFastForward"),
                GivenItem("{revision}", "revision"),
                TrueItem("--abort", "abort"),
                TrueItem("--continue", "continue"),
            ],
            Template("git/branch/Merge"));

        Assert.Equal(
            [
                new("git", null),
                new("-c", null),
                new("core.editor=:", null),
                new("rebase", null),
                TrueItem("--autostash", "autostash"),
                GivenItem("{upstream}", "upstream"),
                TrueItem("--abort", "abort"),
                TrueItem("--continue", "continue"),
                TrueItem("--skip", "skip"),
            ],
            Template("git/branch/Rebase"));
    }

    [Fact(DisplayName = "git 读取在无参数时展开为固定命令行")]
    public void ReadWithoutArgumentsExpandsToFixedCommandLines()
    {
        Assert.Equal(["git", "status", "--short", "--branch"], Argv("git/read/Status", Given()));
        Assert.Equal(["git", "branch", "--all", "--verbose", "--list"], Argv("git/read/Branches", Given()));
    }

    [Fact(DisplayName = "状态携带未跟踪与路径")]
    public void StatusCarriesUntrackedAndPaths()
    {
        Assert.Equal(
            ["git", "status", "--short", "--branch", "--untracked-files=all", "--", "a.txt"],
            Argv("git/read/Status", Given(("untracked", "all"), ("paths", OnePath))));
    }

    [Fact(DisplayName = "差异携带过滤修订与排除路径")]
    public void DiffCarriesFiltersRevisionAndExcludedPaths()
    {
        Assert.Equal(["git", "diff", "--"], Argv("git/read/Diff", Given()));
        Assert.Equal(["git", "diff", "--", "a.txt", "b.txt"], Argv("git/read/Diff", Given(("paths", TwoPaths))));
        Assert.Equal(
            ["git", "diff", "--staged", "HEAD~1", "--", "a.txt"],
            Argv("git/read/Diff", Given(("staged", true), ("revision", "HEAD~1"), ("paths", OnePath))));
        Assert.Equal(["git", "diff", "HEAD~1", "--"], Argv("git/read/Diff", Given(("revision", "HEAD~1"))));
        Assert.Equal(["git", "diff", "--"], Argv("git/read/Diff", Given(("staged", false))));
        Assert.Equal(
            ["git", "diff", "--stat", "--name-status", "--diff-filter=M", "HEAD", "--", "a.txt"],
            Argv("git/read/Diff", Given(
                ("stat", true),
                ("nameStatus", true),
                ("diffFilter", "M"),
                ("revision", "HEAD"),
                ("paths", OnePath))));
        Assert.Equal(
            ["git", "diff", "--", "a.txt", ":(exclude)docs", ":(exclude)bin"],
            Argv("git/read/Diff", Given(("paths", OnePath), ("excludePaths", TwoExcludes))));
    }

    [Fact(DisplayName = "差异拒绝名称模式与状态模式同时使用")]
    public void DiffRejectsNameOnlyAndNameStatusTogether()
    {
        CommandTool tool = new(Definition("git/read/Diff"), FixedTestRoot.Of("git-tools-tests"));

        ErrorOr<ToolPayload> result = tool.Function.Invoke(new ToolCallArguments(Given(("nameOnly", true), ("nameStatus", true))));

        Assert.True(result.IsError);
        Assert.Equal(ToolErrorCodes.Argument, result.FirstError.Code);
        Assert.Contains("只能给出一个", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "日志携带过滤修订与排除路径")]
    public void LogCarriesFiltersRevisionAndExcludedPaths()
    {
        Assert.Equal(
            ["git", "log", "--oneline", "--decorate", "--max-count=20", "--"],
            Argv("git/read/Log", Given(("count", "20"))));
        Assert.Equal(
            ["git", "log", "--oneline", "--decorate", "--max-count=20", "--", "a.txt"],
            Argv("git/read/Log", Given(("count", "20"), ("paths", OnePath))));
        Assert.Equal(
            [
                "git", "log", "--oneline", "--decorate", "--max-count=20",
                "--author=DrMelt", "--grep=工具", "--since=2026-01-01", "--until=2026-12-31",
                "--stat", "--first-parent", "main", "--", "a.txt", ":(exclude)docs", ":(exclude)bin",
            ],
            Argv("git/read/Log", Given(
                ("count", "20"),
                ("author", "DrMelt"),
                ("grep", "工具"),
                ("since", "2026-01-01"),
                ("until", "2026-12-31"),
                ("stat", true),
                ("firstParent", true),
                ("revision", "main"),
                ("paths", OnePath),
                ("excludePaths", TwoExcludes))));
        Assert.Equal("缺少参数 count。", Rejected("git/read/Log", Given()));
    }

    [Fact(DisplayName = "查看携带修订统计与路径")]
    public void ShowCarriesRevisionStatAndPaths()
    {
        Assert.Equal(["git", "show", "HEAD"], Argv("git/read/Show", Given(("revision", "HEAD"))));
        Assert.Equal(
            ["git", "show", "--stat", "--first-parent", "HEAD", "--", "a.txt"],
            Argv("git/read/Show", Given(("revision", "HEAD"), ("stat", true), ("firstParent", true), ("paths", OnePath))));
        Assert.Equal("缺少参数 revision。", Rejected("git/read/Show", Given()));
    }

    [Fact(DisplayName = "分支携带模式")]
    public void BranchesCarriesPattern()
    {
        Assert.Equal(
            ["git", "branch", "--all", "--verbose", "--list", "main*"],
            Argv("git/read/Branches", Given(("pattern", "main*"))));
    }

    [Fact(DisplayName = "预览函数固定标志并携带路径")]
    public void PreviewFunctionsFixTheFlagAndCarryPaths()
    {
        Assert.All(
            ["git/read/PreviewAdd", "git/read/PreviewCommit", "git/read/PreviewRemove"],
            path =>
            {
                CommandToolDefinition definition = Definition(path);

                Assert.DoesNotContain(definition.Parameters, parameter => parameter.Name.Value == "dryRun");
                Assert.Contains(definition.Template, item => item.Text == "--dry-run" && item.When is null);
            });

        Assert.Equal(
            ["git", "add", "--dry-run", "--", "a.txt"],
            Argv("git/read/PreviewAdd", Given(("paths", OnePath))));
        Assert.Equal(
            ["git", "add", "--dry-run", "--", "a.txt", ":(exclude)docs"],
            Argv("git/read/PreviewAdd", Given(("paths", OnePath), ("excludePaths", DocsPath))));
        Assert.Equal("缺少参数 paths。", Rejected("git/read/PreviewAdd", Given()));

        Assert.Equal(
            ["git", "commit", "--dry-run", "--short", "--branch"],
            Argv("git/read/PreviewCommit", Given()));
        Assert.Equal(
            ["git", "commit", "--dry-run", "--short", "--branch"],
            Argv("git/read/PreviewCommit", Given(("excludePaths", DocsPath))));
        Assert.Equal(
            ["git", "commit", "--dry-run", "--short", "--branch", "--", "a.txt"],
            Argv("git/read/PreviewCommit", Given(("paths", OnePath))));
        Assert.Equal(
            ["git", "commit", "--dry-run", "--short", "--branch", "--", "a.txt", ":(exclude)docs"],
            Argv("git/read/PreviewCommit", Given(("paths", OnePath), ("excludePaths", DocsPath))));

        Assert.Equal(
            ["git", "rm", "-r", "--dry-run", "--", "a.txt"],
            Argv("git/read/PreviewRemove", Given(("paths", OnePath))));
        Assert.Equal(
            ["git", "rm", "-r", "--dry-run", "--cached", "--", "a.txt"],
            Argv("git/read/PreviewRemove", Given(("cached", true), ("paths", OnePath))));
        Assert.Equal(
            ["git", "rm", "-r", "--dry-run", "--", "a.txt", ":(exclude)docs"],
            Argv("git/read/PreviewRemove", Given(("paths", OnePath), ("excludePaths", DocsPath))));
        Assert.Equal("缺少参数 paths。", Rejected("git/read/PreviewRemove", Given()));
    }

    [Fact(DisplayName = "添加与恢复携带必填路径与排除路径")]
    public void AddAndRestoreCarryRequiredPathsAndExcludedPaths()
    {
        Assert.Equal(["git", "add", "--", "a.txt"], Argv("git/write/Add", Given(("paths", OnePath))));
        Assert.Equal(
            ["git", "add", "--", "a.txt", ":(exclude)docs", ":(exclude)bin"],
            Argv("git/write/Add", Given(("paths", OnePath), ("excludePaths", TwoExcludes))));
        Assert.Equal("缺少参数 paths。", Rejected("git/write/Add", Given()));

        Assert.Equal(["git", "restore", "--", "a.txt"], Argv("git/write/Restore", Given(("paths", OnePath))));
        Assert.Equal(
            ["git", "restore", "--staged", "--", "a.txt"],
            Argv("git/write/Restore", Given(("staged", true), ("paths", OnePath))));
        Assert.Equal(
            ["git", "restore", "--", "a.txt", ":(exclude)docs"],
            Argv("git/write/Restore", Given(("paths", OnePath), ("excludePaths", DocsPath))));
        Assert.Equal("缺少参数 paths。", Rejected("git/write/Restore", Given()));
    }

    [Fact(DisplayName = "提交携带消息可选路径与排除路径")]
    public void CommitCarriesMessageOptionalPathsAndExcludedPaths()
    {
        // excludePaths 只在给出 paths 时生效，单独给出时排除项不进入命令
        Assert.Equal(
            ["git", "commit", "-m", "首次提交"],
            Argv("git/write/Commit", Given(("message", "首次提交"))));
        Assert.Equal(
            ["git", "commit", "-m", "首次提交"],
            Argv("git/write/Commit", Given(("message", "首次提交"), ("excludePaths", DocsPath))));
        Assert.Equal(
            ["git", "commit", "-m", "首次提交"],
            Argv("git/write/Commit", Given(("message", "首次提交"), ("paths", Array.Empty<string>()), ("excludePaths", DocsPath))));
        Assert.Equal(
            ["git", "commit", "-m", "首次提交", "--", "a.txt"],
            Argv("git/write/Commit", Given(("message", "首次提交"), ("paths", OnePath))));
        Assert.Equal(
            ["git", "commit", "-m", "首次提交", "--", "a.txt", ":(exclude)docs"],
            Argv("git/write/Commit", Given(("message", "首次提交"), ("paths", OnePath), ("excludePaths", DocsPath))));
        Assert.Equal("缺少参数 message。", Rejected("git/write/Commit", Given()));
    }

    [Fact(DisplayName = "移除携带缓存路径与排除路径")]
    public void RemoveCarriesCachedPathsAndExcludedPaths()
    {
        Assert.Equal(["git", "rm", "-r", "--", "a.txt"], Argv("git/write/Remove", Given(("paths", OnePath))));
        Assert.Equal(
            ["git", "rm", "-r", "--cached", "--", "a.txt", "b.txt"],
            Argv("git/write/Remove", Given(("cached", true), ("paths", TwoPaths))));
        Assert.Equal(
            ["git", "rm", "-r", "--", "a.txt", ":(exclude)docs"],
            Argv("git/write/Remove", Given(("paths", OnePath), ("excludePaths", DocsPath))));
        Assert.Equal("缺少参数 paths。", Rejected("git/write/Remove", Given()));
    }

    [Fact(DisplayName = "清理携带试运行强制与路径")]
    public void CleanCarriesDryRunForceAndPaths()
    {
        Assert.Equal(["git", "clean", "-d", "--", "a.txt"], Argv("git/write/Clean", Given(("paths", OnePath))));
        Assert.Equal(
            ["git", "clean", "-d", "--dry-run", "--", "a.txt"],
            Argv("git/write/Clean", Given(("paths", OnePath), ("dryRun", true))));
        Assert.Equal(
            ["git", "clean", "-d", "--dry-run", "--force", "--", "a.txt", "b.txt"],
            Argv("git/write/Clean", Given(("paths", TwoPaths), ("dryRun", true), ("force", true))));
        Assert.Equal("缺少参数 paths。", Rejected("git/write/Clean", Given()));
    }

    [Fact(DisplayName = "应用补四携带检查统计反向与补四")]
    public void ApplyCarriesCheckStatReverseAndPatch()
    {
        Assert.Equal(["git", "apply", "fix.patch"], Argv("git/write/Apply", Given(("patch", "fix.patch"))));
        Assert.Equal(
            ["git", "apply", "--check", "fix.patch"],
            Argv("git/write/Apply", Given(("check", true), ("patch", "fix.patch"))));
        Assert.Equal(
            ["git", "apply", "--stat", "--reverse", "fix.patch"],
            Argv("git/write/Apply", Given(("stat", true), ("reverse", true), ("patch", "fix.patch"))));
        Assert.Equal("缺少参数 patch。", Rejected("git/write/Apply", Given()));
    }

    [Fact(DisplayName = "合并携带修订快进标志与模式")]
    public void MergeCarriesRevisionFastForwardFlagsAndModes()
    {
        Assert.Equal(
            ["git", "-c", "core.editor=:", "merge", "topic"],
            Argv("git/branch/Merge", Given(("revision", "topic"))));
        Assert.Equal(
            ["git", "-c", "core.editor=:", "merge", "--ff-only", "topic"],
            Argv("git/branch/Merge", Given(("revision", "topic"), ("fastForwardOnly", true))));
        Assert.Equal(
            ["git", "-c", "core.editor=:", "merge", "--no-ff", "topic"],
            Argv("git/branch/Merge", Given(("revision", "topic"), ("noFastForward", true))));
        Assert.Equal(
            ["git", "-c", "core.editor=:", "merge", "--abort"],
            Argv("git/branch/Merge", Given(("abort", true))));
        Assert.Equal(
            ["git", "-c", "core.editor=:", "merge", "--continue"],
            Argv("git/branch/Merge", Given(("continue", true))));
    }

    [Fact(DisplayName = "变基携带上游自动暂存与模式")]
    public void RebaseCarriesUpstreamAutostashAndModes()
    {
        Assert.Equal(
            ["git", "-c", "core.editor=:", "rebase", "main"],
            Argv("git/branch/Rebase", Given(("upstream", "main"))));
        Assert.Equal(
            ["git", "-c", "core.editor=:", "rebase", "--autostash", "main"],
            Argv("git/branch/Rebase", Given(("upstream", "main"), ("autostash", true))));
        Assert.Equal(
            ["git", "-c", "core.editor=:", "rebase", "--abort"],
            Argv("git/branch/Rebase", Given(("abort", true))));
        Assert.Equal(
            ["git", "-c", "core.editor=:", "rebase", "--continue"],
            Argv("git/branch/Rebase", Given(("continue", true))));
        Assert.Equal(
            ["git", "-c", "core.editor=:", "rebase", "--skip"],
            Argv("git/branch/Rebase", Given(("skip", true))));
    }

    [Fact(DisplayName = "合并与变基拒绝冲突的模式参数")]
    public void MergeAndRebaseRejectConflictingModeArguments()
    {
        CommandTool merge = new(Definition("git/branch/Merge"), FixedTestRoot.Of("git-tools-tests"));
        CommandTool rebase = new(Definition("git/branch/Rebase"), FixedTestRoot.Of("git-tools-tests"));

        ErrorOr<ToolPayload> bothFastForward = merge.Function.Invoke(new ToolCallArguments(Given(("revision", "topic"), ("fastForwardOnly", true), ("noFastForward", true))));

        bothFastForward.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("只能给出一个", bothFastForward.FirstError.Description, StringComparison.Ordinal);

        ErrorOr<ToolPayload> revisionWithAbort = merge.Function.Invoke(new ToolCallArguments(Given(("revision", "topic"), ("abort", true))));

        revisionWithAbort.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("只能给出一个", revisionWithAbort.FirstError.Description, StringComparison.Ordinal);

        ErrorOr<ToolPayload> fastForwardWithContinue = merge.Function.Invoke(new ToolCallArguments(Given(("fastForwardOnly", true), ("continue", true))));

        fastForwardWithContinue.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("只能给出一个", fastForwardWithContinue.FirstError.Description, StringComparison.Ordinal);

        ErrorOr<ToolPayload> upstreamWithAbort = rebase.Function.Invoke(new ToolCallArguments(Given(("upstream", "main"), ("abort", true))));

        upstreamWithAbort.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("只能给出一个", upstreamWithAbort.FirstError.Description, StringComparison.Ordinal);

        ErrorOr<ToolPayload> autostashWithSkip = rebase.Function.Invoke(new ToolCallArguments(Given(("autostash", true), ("skip", true))));

        autostashWithSkip.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("只能给出一个", autostashWithSkip.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "裸值拒绝前导短横线")]
    public void BareValuesRejectLeadingDash()
    {
        Assert.Equal(
            "参数 revision 的值不能以 - 开头。",
            Rejected("git/read/Show", Given(("revision", "--output=x"))));
        Assert.Equal(
            "参数 revision 的值不能以 - 开头。",
            Rejected("git/read/Diff", Given(("revision", "--output=x"))));
        Assert.Equal(
            "参数 branch 的值不能以 - 开头。",
            Rejected("git/branch/Switch", Given(("branch", "--orphan"))));
        Assert.Equal(
            "参数 pattern 的值不能以 - 开头。",
            Rejected("git/read/Branches", Given(("pattern", "--all"))));
        Assert.Equal(
            "参数 revision 的值不能以 - 开头。",
            Rejected("git/branch/Merge", Given(("revision", "--abort"))));
        Assert.Equal(
            "参数 upstream 的值不能以 - 开头。",
            Rejected("git/branch/Rebase", Given(("upstream", "--force"))));
    }

    [Fact(DisplayName = "声明允许前导短横线的参数接受该值")]
    public void ParametersDeclaringLeadingDashAcceptIt()
    {
        Assert.Equal(
            ["git", "commit", "-m", "--amend"],
            Argv("git/write/Commit", Given(("message", "--amend"))));
        Assert.True(Parameter(Definition("git/write/Commit"), "message").AllowLeadingDash);
        Assert.All(
            GitTools.Definitions
                .SelectMany(definition => definition.Parameters)
                .Where(parameter => parameter.IsPath),
            parameter => Assert.False(parameter.AllowLeadingDash));
        Assert.False(Parameter(Definition("git/read/Diff"), "revision").AllowLeadingDash);
        Assert.False(Parameter(Definition("git/branch/Switch"), "branch").AllowLeadingDash);
    }

    [Fact(DisplayName = "路径魔法在展开前被拒绝")]
    public void PathMagicIsRejectedBeforeExpanding()
    {
        CommandTool tool = new(Definition("git/read/Diff"), FixedTestRoot.Of("git-tools-tests"));

        ErrorOr<ToolPayload> result = tool.Function.Invoke(new ToolCallArguments(Given(("paths", MagicPaths))));

        Assert.True(result.IsError);
        Assert.Equal("路径参数 paths 不能以 : 开头。", result.FirstError.Description);
    }

    [Fact(DisplayName = "切换携带分支与可选创建")]
    public void SwitchCarriesBranchAndOptionalCreate()
    {
        Assert.Equal(["git", "switch", "topic"], Argv("git/branch/Switch", Given(("branch", "topic"))));
        Assert.Equal(["git", "switch", "topic"], Argv("git/branch/Switch", Given(("branch", "topic"), ("create", false))));
        Assert.Equal(["git", "switch", "-c", "topic"], Argv("git/branch/Switch", Given(("branch", "topic"), ("create", true))));
        Assert.Equal("缺少参数 branch。", Rejected("git/branch/Switch", Given()));
    }

    [Fact(DisplayName = "git 参数声明开关列表与必填值")]
    public void ParametersDeclareSwitchesListsAndRequiredValues()
    {
        CommandToolDefinition diff = Definition("git/read/Diff");

        Assert.True(Parameter(diff, "staged").IsFlag);
        Assert.True(Parameter(diff, "stat").IsFlag);
        Assert.True(Parameter(diff, "nameOnly").IsFlag);
        Assert.True(Parameter(diff, "nameStatus").IsFlag);
        Assert.False(Parameter(diff, "diffFilter").Required);
        Assert.True(Parameter(diff, "paths").IsList);
        Assert.True(Parameter(diff, "excludePaths").IsList);
        Assert.False(Parameter(diff, "revision").Required);

        CommandToolDefinition log = Definition("git/read/Log");

        Assert.True(Parameter(log, "count").Required);
        Assert.True(Parameter(log, "stat").IsFlag);
        Assert.True(Parameter(log, "firstParent").IsFlag);
        Assert.False(Parameter(log, "author").Required);
        Assert.False(Parameter(log, "grep").Required);
        Assert.False(Parameter(log, "since").Required);
        Assert.False(Parameter(log, "until").Required);
        Assert.True(Parameter(log, "paths").IsList);
        Assert.True(Parameter(log, "excludePaths").IsList);

        CommandToolDefinition show = Definition("git/read/Show");

        Assert.True(Parameter(show, "stat").IsFlag);
        Assert.True(Parameter(show, "firstParent").IsFlag);
        Assert.True(Parameter(show, "paths").IsList);

        CommandToolDefinition status = Definition("git/read/Status");

        Assert.False(Parameter(status, "untracked").Required);
        Assert.True(Parameter(status, "paths").IsList);

        Assert.False(Parameter(Definition("git/read/Branches"), "pattern").Required);

        CommandToolDefinition previewAdd = Definition("git/read/PreviewAdd");

        Assert.True(Parameter(previewAdd, "paths").Required);
        Assert.True(Parameter(previewAdd, "paths").IsList);
        Assert.True(Parameter(previewAdd, "excludePaths").IsList);

        CommandToolDefinition previewCommit = Definition("git/read/PreviewCommit");

        Assert.False(Parameter(previewCommit, "paths").Required);
        Assert.True(Parameter(previewCommit, "paths").IsList);
        Assert.True(Parameter(previewCommit, "excludePaths").IsList);

        CommandToolDefinition previewRemove = Definition("git/read/PreviewRemove");

        Assert.True(Parameter(previewRemove, "cached").IsFlag);
        Assert.True(Parameter(previewRemove, "paths").Required);
        Assert.True(Parameter(previewRemove, "excludePaths").IsList);

        CommandToolDefinition commit = Definition("git/write/Commit");

        Assert.True(Parameter(commit, "message").Required);
        Assert.True(Parameter(commit, "paths").IsList);
        Assert.False(Parameter(commit, "paths").Required);
        Assert.True(Parameter(commit, "excludePaths").IsList);

        Assert.True(Parameter(Definition("git/write/Add"), "paths").Required);
        Assert.True(Parameter(Definition("git/write/Add"), "excludePaths").IsList);
        Assert.True(Parameter(Definition("git/write/Restore"), "staged").IsFlag);
        Assert.True(Parameter(Definition("git/write/Restore"), "excludePaths").IsList);
        Assert.True(Parameter(Definition("git/branch/Switch"), "create").IsFlag);
        Assert.True(Parameter(Definition("git/branch/Switch"), "branch").Required);

        CommandToolDefinition remove = Definition("git/write/Remove");

        Assert.True(Parameter(remove, "cached").IsFlag);
        Assert.True(Parameter(remove, "paths").Required);
        Assert.True(Parameter(remove, "excludePaths").IsList);

        CommandToolDefinition clean = Definition("git/write/Clean");

        Assert.True(Parameter(clean, "dryRun").IsFlag);
        Assert.True(Parameter(clean, "force").IsFlag);
        Assert.True(Parameter(clean, "paths").Required);

        CommandToolDefinition apply = Definition("git/write/Apply");

        Assert.True(Parameter(apply, "check").IsFlag);
        Assert.True(Parameter(apply, "stat").IsFlag);
        Assert.True(Parameter(apply, "reverse").IsFlag);
        Assert.True(Parameter(apply, "patch").Required);

        CommandToolDefinition merge = Definition("git/branch/Merge");

        Assert.True(Parameter(merge, "fastForwardOnly").IsFlag);
        Assert.True(Parameter(merge, "noFastForward").IsFlag);
        Assert.True(Parameter(merge, "abort").IsFlag);
        Assert.True(Parameter(merge, "continue").IsFlag);
        Assert.False(Parameter(merge, "revision").Required);

        CommandToolDefinition rebase = Definition("git/branch/Rebase");

        Assert.True(Parameter(rebase, "autostash").IsFlag);
        Assert.True(Parameter(rebase, "skip").IsFlag);
        Assert.False(Parameter(rebase, "upstream").Required);
    }

    [Fact(DisplayName = "路径值声明为路径参数")]
    public void PathValuesAreDeclaredAsPathParameters()
    {
        Assert.All(
            [
                ("git/read/Diff", "paths"),
                ("git/read/Diff", "excludePaths"),
                ("git/read/Log", "paths"),
                ("git/read/Log", "excludePaths"),
                ("git/read/Show", "paths"),
                ("git/read/Status", "paths"),
                ("git/read/PreviewAdd", "paths"),
                ("git/read/PreviewAdd", "excludePaths"),
                ("git/read/PreviewCommit", "paths"),
                ("git/read/PreviewCommit", "excludePaths"),
                ("git/read/PreviewRemove", "paths"),
                ("git/read/PreviewRemove", "excludePaths"),
                ("git/write/Add", "paths"),
                ("git/write/Add", "excludePaths"),
                ("git/write/Commit", "paths"),
                ("git/write/Commit", "excludePaths"),
                ("git/write/Restore", "paths"),
                ("git/write/Restore", "excludePaths"),
                ("git/write/Remove", "paths"),
                ("git/write/Remove", "excludePaths"),
                ("git/write/Clean", "paths"),
                ("git/write/Apply", "patch"),
            ],
            entry => Assert.True(Parameter(Definition(entry.Item1), entry.Item2).IsPath));

        Assert.False(Parameter(Definition("git/read/Show"), "revision").IsPath);
        Assert.False(Parameter(Definition("git/read/Log"), "author").IsPath);
        Assert.False(Parameter(Definition("git/branch/Switch"), "branch").IsPath);
        Assert.False(Parameter(Definition("git/branch/Merge"), "revision").IsPath);
        Assert.False(Parameter(Definition("git/branch/Rebase"), "upstream").IsPath);
        Assert.False(Parameter(Definition("git/write/Commit"), "message").IsPath);
    }

    [Fact(DisplayName = "git 工具携带全部定义")]
    public void ToolsCarryEveryDefinition()
    {
        IReadOnlyList<ToolFunction> functions =
        [
            .. GitTools.Definitions.Select(definition => new CommandTool(definition, FixedTestRoot.Of("git-tools-tests")).Function),
        ];

        Assert.Equal(GitTools.Definitions.Count, functions.Count);
        Assert.All(
            functions.Zip(GitTools.Definitions),
            pair => Assert.Equal(pair.Second.Definition.Path, pair.First.Definition.Path));
    }

    /// <summary>按完整路径取命令定义。</summary>
    private static CommandToolDefinition Definition(string path) =>
        GitTools.Definitions.Single(definition => definition.Definition.Path.Value == path);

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

        Assert.True(argv.IsError);

        return argv.FirstError.Description;
    }

    /// <summary>一次调用的实参。</summary>
    private static Dictionary<string, object?> Given(params (string Name, object? Value)[] values) =>
        values.ToDictionary(value => value.Name, value => value.Value);
}
