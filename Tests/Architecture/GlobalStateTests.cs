using System.Text.RegularExpressions;
using Xunit;
using static Kuroe.Architecture.Tests.Support.RepositoryLayout;

namespace Kuroe.Architecture.Tests;

/// <summary>全局状态边界：静态成员只允许不可变常量与纯函数，时钟随机源与环境只在系统适配器与组合根读取。</summary>
public sealed partial class GlobalStateTests
{
    /// <summary>静态成员声明的公共前缀，排除不可变字段与类型声明。</summary>
    private const string StaticMember =
        @"\bstatic\s+(?!readonly\b|const\b|class\b|partial\b|async\b|void\b|extern\b|unsafe\b)[\w<>,?\[\]\.\s]+\s+\w+\s*";

    /// <summary>系统适配器与组合根，允许读取时钟、随机源与环境。</summary>
    private static readonly string[] AmbientAllowlist =
    [
        "Kuroe/Engine/Host/Composition/Core/ServiceCollectionExtensions.cs",
        "Kuroe/Engine/Host/FlowIntegration/GraphFlow/Core/GraphFlowServiceCollectionExtensions.cs",
        "Kuroe/Engine/Host/Composition/Core/Configuration/FileSystem/KuroePaths.cs",
        "Kuroe/Entry/Cli/CliCommandLine.cs",
        "Kuroe/Entry/Console/TuiPreferences.cs",
        "Kuroe/Application/Contract/Session.cs",
        "Kuroe/Application/Model/Identifiers.cs",
        "Kuroe/Transport/Http/Client/KuroeNetworkClientSession.cs",
        "Kuroe/Entry/Server/Program.cs",
        "Kuroe/Entry/EventGateway/Program.cs",
        "Kuroe/Entry/EventGateway/Hosting/GatewayHost.cs",
        "FileSystem/Core/SystemWorkspaceFiles.cs",
        "Kuroe/Engine/Kernel/TaskModel/Contract/TaskId.cs",
        "Kuroe/Engine/Maf/Control/Core/GuidCheckpointIdSource.cs",
    ];

    [Fact(DisplayName = "源码不含可变的静态字段")]
    public void SourceHasNoMutableStaticFields() =>
        AssertAbsent(StaticField(), [], "声明了非 readonly 的静态字段");

    [Fact(DisplayName = "静态属性不带写入器")]
    public void StaticPropertiesHaveNoSetter() =>
        AssertAbsent(StaticSetter(), [], "静态属性带写入器");

    [Fact(DisplayName = "时钟随机源与环境只在系统适配器与组合根读取")]
    public void AmbientStateIsReadOnlyInAdaptersAndComposition() =>
        AssertAbsent(AmbientAccess(), AmbientAllowlist, "在适配器与组合根之外读取环境状态");

    private static void AssertAbsent(Regex pattern, string[] allowlist, string message)
    {
        foreach ((string file, string text) in CodeTexts())
        {
            if (allowlist.Contains(Path.GetRelativePath(SourceRoot, file).Replace('\\', '/')))
            {
                continue;
            }

            Match match = pattern.Match(text);
            int line = match.Success ? text[..match.Index].Count(ch => ch == '\n') + 1 : 0;
            Assert.False(match.Success, $"{file}:{line} {message}：{match.Value.Trim()}");
        }
    }

    /// <summary>注释行置空后的源码全文，行号与源文件一致，跨行声明可被匹配。</summary>
    private static IEnumerable<(string File, string Text)> CodeTexts()
    {
        foreach (string file in SourceFiles(SourceRoot))
        {
            IEnumerable<string> lines = File.ReadLines(file)
                .Select(line => line.TrimStart().StartsWith('/') || line.TrimStart().StartsWith('*')
                    ? string.Empty
                    : line);
            yield return (file, string.Join('\n', lines));
        }
    }

    [GeneratedRegex(StaticMember + @"(?:=(?![=>])[^;]*)?;", RegexOptions.Compiled)]
    private static partial Regex StaticField();

    [GeneratedRegex(StaticMember + @"\{[^}]*\b(?:set|init)\b", RegexOptions.Compiled)]
    private static partial Regex StaticSetter();

    [GeneratedRegex(@"\b(?:Guid\.(?:NewGuid|CreateVersion7)|Random\.Shared|Environment\.(?:GetEnvironmentVariable|CurrentDirectory|ProcessId)|Directory\.GetCurrentDirectory|TimeProvider\.System|DateTime(?:Offset)?\.(?:Now|UtcNow))\b", RegexOptions.Compiled)]
    private static partial Regex AmbientAccess();
}
