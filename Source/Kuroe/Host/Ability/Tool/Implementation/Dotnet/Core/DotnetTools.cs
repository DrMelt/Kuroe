using Kuroe.Host.Platform;
using Kuroe.Host.Ability.Tool.Implementation.Command.Contract;
using Kuroe.Host.Ability.Tool.Implementation.Dotnet.Read;
using Kuroe.Host.Ability.Tool.Implementation.Dotnet.Write;

namespace Kuroe.Host.Ability.Tool.Implementation.Dotnet;

/// <summary>内置 dotnet 工具面：只读的函数在 dotnet/read，会改动项目与产物的函数在 dotnet/write。
/// 全部函数都是命令工具定义，模板展开与进程执行复用命令面，命令在路径基准目录执行。</summary>
public static class DotnetTools
{
    /// <summary>全部函数的命令定义，按只读与改动分组，模板与参数在各函数文件里给出。</summary>
    public static IReadOnlyList<CommandToolDefinition> Definitions { get; } = Create();

    /// <summary>装配定义并校验模板与参数的一致性。</summary>
    private static IReadOnlyList<CommandToolDefinition> Create()
    {
        IReadOnlyList<CommandToolDefinition> definitions =
        [
            Info.Definition with { Variables = [PathVariables.RootName] },
            ListSdks.Definition with { Variables = [PathVariables.RootName] },
            ListPackages.Definition with { Variables = [PathVariables.RootName] },
            NugetSources.Definition with { Variables = [PathVariables.RootName] },
            VerifyFormat.Definition with { Variables = [PathVariables.RootName] },
            Build.Definition with { Variables = [PathVariables.RootName] },
            Test.Definition with { Variables = [PathVariables.RootName] },
            TestMtp.Definition with { Variables = [PathVariables.RootName] },
            Run.Definition with { Variables = [PathVariables.RootName] },
            Restore.Definition with { Variables = [PathVariables.RootName] },
            Format.Definition with { Variables = [PathVariables.RootName] },
            Publish.Definition with { Variables = [PathVariables.RootName] },
            AddPackage.Definition with { Variables = [PathVariables.RootName] },
        ];

        IReadOnlyList<CommandToolDefinition> withWorkingPath =
            [.. definitions.Select(definition => definition with { WorkingPath = "{root}" })];

        CommandToolValidation.EnsureValid(withWorkingPath);

        return withWorkingPath;
    }
}