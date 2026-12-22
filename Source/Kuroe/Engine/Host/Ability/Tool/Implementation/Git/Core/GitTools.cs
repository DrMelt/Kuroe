using Kuroe.Host.Platform;
using Kuroe.Host.Ability.Tool.Implementation.Command.Contract;
using Kuroe.Host.Ability.Tool.Implementation.Git.Branch;
using Kuroe.Host.Ability.Tool.Implementation.Git.Read;
using Kuroe.Host.Ability.Tool.Implementation.Git.Write;

namespace Kuroe.Host.Ability.Tool.Implementation.Git;

/// <summary>内置 git 工具面：十七个函数都是命令工具定义，模板展开与进程执行复用命令面，命令在路径基准目录执行。</summary>
public static class GitTools
{
    /// <summary>十七个函数的命令定义，按只读、当前分支改动与分支操作分组，模板与参数在各函数文件里给出。</summary>
    public static IReadOnlyList<CommandToolDefinition> Definitions { get; } = Create();

    /// <summary>装配定义并校验模板与参数的一致性。</summary>
    private static IReadOnlyList<CommandToolDefinition> Create()
    {
        IReadOnlyList<CommandToolDefinition> definitions =
        [
            Status.Definition with { Variables = [PathVariables.RootName] },
            Diff.Definition with { Variables = [PathVariables.RootName] },
            Log.Definition with { Variables = [PathVariables.RootName] },
            Show.Definition with { Variables = [PathVariables.RootName] },
            Branches.Definition with { Variables = [PathVariables.RootName] },
            PreviewAdd.Definition with { Variables = [PathVariables.RootName] },
            PreviewCommit.Definition with { Variables = [PathVariables.RootName] },
            PreviewRemove.Definition with { Variables = [PathVariables.RootName] },
            Add.Definition with { Variables = [PathVariables.RootName] },
            Commit.Definition with { Variables = [PathVariables.RootName] },
            Restore.Definition with { Variables = [PathVariables.RootName] },
            Remove.Definition with { Variables = [PathVariables.RootName] },
            Clean.Definition with { Variables = [PathVariables.RootName] },
            Apply.Definition with { Variables = [PathVariables.RootName] },
            Switch.Definition with { Variables = [PathVariables.RootName] },
            Merge.Definition with { Variables = [PathVariables.RootName] },
            Rebase.Definition with { Variables = [PathVariables.RootName] },
        ];

        IReadOnlyList<CommandToolDefinition> withWorkingPath =
            [.. definitions.Select(definition => definition with { WorkingPath = "{root}" })];

        CommandToolValidation.EnsureValid(withWorkingPath);

        return withWorkingPath;
    }
}