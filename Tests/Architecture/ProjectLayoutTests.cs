using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;
using static Kuroe.Architecture.Tests.Support.RepositoryLayout;

namespace Kuroe.Architecture.Tests;

/// <summary>项目布局：源项目名、测试项目目录与命名、解决方案清单、命名空间根。</summary>
public sealed partial class ProjectLayoutTests
{
    private static readonly string UnitRoot = Path.Combine(TestsRoot, "Unit");
    private static readonly string IntegrationRoot = Path.Combine(TestsRoot, "Integration");
    private static readonly string ArchitectureRoot = Path.Combine(TestsRoot, "Architecture");
    private static readonly string SupportRoot = Path.Combine(TestsRoot, "Support");

    [GeneratedRegex(@"^\s*namespace\s+([^;{\s]+)", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex NamespaceDeclaration();

    [Fact(DisplayName = "源项目名与目录一致")]
    public void SourceProjectNamesMatchDirectories()
    {
        foreach (string project in ProjectFiles(SourceRoot))
        {
            Assert.Equal(ExpectedSourceProjectName(project), Path.GetFileNameWithoutExtension(project));
        }
    }

    [Fact(DisplayName = "测试项目目录与命名镜像源项目")]
    public void TestProjectsMirrorSourceProjects()
    {
        Dictionary<string, string> sources = ProjectFiles(SourceRoot)
            .ToDictionary(project => Path.GetFileNameWithoutExtension(project), project => project);

        foreach (string project in ProjectFiles(TestsRoot))
        {
            string name = Path.GetFileNameWithoutExtension(project);
            if (name.EndsWith(".TestSupport", StringComparison.Ordinal))
            {
                Assert.True(IsUnder(project, SupportRoot), $"{name} 不在 Tests/Support 下。");
                Assert.Equal(name, Path.GetFileName(DirectoryOf(project)));
                continue;
            }

            if (name == "Kuroe.Architecture.Tests")
            {
                Assert.True(IsUnder(project, ArchitectureRoot), $"{name} 不在 Tests/Architecture 下。");
                continue;
            }

            if (name is "Kuroe.Integration.Tests" or "Kuroe.FlowDescription.Compilation.Integration.Tests")
            {
                Assert.True(IsUnder(project, IntegrationRoot), $"{name} 不在 Tests/Integration 下。");
                continue;
            }

            Assert.True(
                name.EndsWith(".Tests", StringComparison.Ordinal),
                $"{name} 不以 .Tests 结尾。");
            string sourceName = name[..^".Tests".Length];
            Assert.True(sources.ContainsKey(sourceName), $"{name} 没有对应的源项目。");
            string source = sources[sourceName];
            string expectedDirectory = Path.Combine(
                UnitRoot,
                Path.GetRelativePath(SourceRoot, DirectoryOf(source)));

            Assert.Equal(expectedDirectory, DirectoryOf(project));
        }
    }

    [Fact(DisplayName = "解决方案包含全部项目且不重复")]
    public void SolutionListsEveryProjectOnce()
    {
        string[] listed = [.. XDocument.Load(Path.Combine(Root, "Kuroe.slnx"))
            .Descendants("Project")
            .Select(element => element.Attribute("Path")?.Value)
            .OfType<string>()
            .Select(path => Path.GetFullPath(Path.Combine(
                Root,
                path.Replace('/', Path.DirectorySeparatorChar))))];
        string[] projects = [.. ProjectFiles(SourceRoot), .. ProjectFiles(TestsRoot)];

        Assert.Equal(
            projects.Order(StringComparer.OrdinalIgnoreCase),
            listed.Order(StringComparer.OrdinalIgnoreCase));
        Assert.Equal(listed.Length, listed.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact(DisplayName = "命名空间根与项目名一致")]
    public void NamespaceRootsMatchProjectNames()
    {
        foreach (string project in ProjectFiles(SourceRoot).Concat(ProjectFiles(TestsRoot)))
        {
            string name = Path.GetFileNameWithoutExtension(project);

            foreach (string file in Directory
                .EnumerateFiles(DirectoryOf(project), "*.cs", SearchOption.AllDirectories)
                .Where(file => !IsBuildOutput(file)))
            {
                string text = File.ReadAllText(file);
                foreach (Match match in NamespaceDeclaration().Matches(text))
                {
                    string value = match.Groups[1].Value;

                    Assert.True(
                        value == name || value.StartsWith($"{name}.", StringComparison.Ordinal),
                        $"{file} 的命名空间 {value} 不以 {name} 为根。");
                }
            }
        }
    }

    [Fact(DisplayName = "源项目按产品与通用分组")]
    public void SourceProjectsAreGroupedIntoProductAndGenericDirectories()
    {
        string[] generic = ["FileSystem", "Process"];

        foreach (string project in ProjectFiles(SourceRoot))
        {
            string[] segments = Segments(project);
            bool product = segments[0] == "Kuroe";
            bool genericRoot = segments.Length > 1 && generic.Contains(segments[0], StringComparer.Ordinal);

            Assert.True(
                product || genericRoot,
                $"{project} 不在产品目录 Kuroe 或通用目录 FileSystem、Process 下。");
        }
    }

    [Fact(DisplayName = "域目录与结构文档一致")]
    public void DomainSubdirectoriesMatchTheStructuralMap()
    {
        AssertDomain("Kuroe", "Application", "Engine", "Entry", "Presentation", "Transport");
        AssertDomain("Kuroe/Engine", "CodeFlow", "Flow", "FlowDescription", "Host", "Kernel", "Maf");
        AssertDomain("Kuroe/Engine/Flow", "Catalog", "Compilation", "Control", "Graph", "Persistence", "Record");
        AssertDomain("Kuroe/Engine/Maf", "Compilation", "Control", "Definition", "Persistence", "Record");
        AssertDomain("Kuroe/Engine/CodeFlow", "Persistence", "Record");
        AssertDomain("Kuroe/Engine/FlowDescription", "Compilation", "Definition", "Description", "Json", "Semantics");
        AssertDomain("Kuroe/Entry", "Cli", "Console", "Server");
        AssertDomain("Kuroe/Application", "Contract", "Core", "Model");
        AssertDomain("Kuroe/Transport", "Client", "Contract", "Http");
        AssertDomain("Kuroe/Transport/Client", "Contract", "Local");
        AssertDomain("Kuroe/Transport/Http", "Client", "Protocol", "Server");
        AssertDomain("Kuroe/Presentation", "Contract", "Core");
        AssertDomain("Kuroe/Engine/Host", "Ability", "Assistant", "Composition", "FlowIntegration", "Platform");
        AssertDomain("Kuroe/Engine/Host/Ability", "Node", "Runner", "Tool");
        AssertDomain("Kuroe/Engine/Host/Ability/Tool", "FileAccess", "Implementation", "Json", "Surface");
        AssertDomain("Kuroe/Engine/Host/FlowIntegration", "Example", "Flow", "GraphFlow", "HostInput", "Library", "Maf");
        AssertDomain("Kuroe/Engine/Kernel", "Control", "Execution", "Input", "Presentation", "Serialization", "TaskModel");
        AssertDomain("Kuroe/Engine/Kernel/TaskModel", "Contract", "Persistence", "Presentation", "Record", "Runtime");
        AssertDomain("Kuroe/Engine/Kernel/TaskModel/Persistence", "FileSystem", "Restoring", "Saving", "Serialization");
        AssertDomain("FileSystem", "Contract", "Core");
        AssertDomain("Process", "Core");
    }

    [Fact(DisplayName = "边界文档与源项目一一对应")]
    public void BoundaryDocumentsMatchSourceProjects()
    {
        string boundaryRoot = Path.Combine(
            Root,
            "docs",
            "dev",
            "architecture",
            "functional-boundary");
        string[] documented =
        [
            .. Directory
                .EnumerateFiles(boundaryRoot, "*.md", SearchOption.AllDirectories)
                .Where(file => Path.GetFileName(file) != "index.md")
                .Select(file => Path.GetFileNameWithoutExtension(file))
                .Order(StringComparer.Ordinal),
        ];
        string[] expected =
        [
            .. ProjectFiles(SourceRoot)
                .Select(project => DocumentSlug(Path.GetFileNameWithoutExtension(project)))
                .Order(StringComparer.Ordinal),
        ];

        Assert.Equal(expected, documented);
    }

    [Fact(DisplayName = "通用项目不引用产品项目")]
    public void GenericProjectsDoNotReferenceProductProjects()
    {
        foreach (string project in ProjectFiles(SourceRoot).Where(project => Segments(project)[0] != "Kuroe"))
        {
            Assert.All(
                ProjectReferences(project),
                reference => Assert.False(
                    IsUnder(reference, KuroeRoot),
                    $"{project} 引用了产品项目 {reference}。"));
        }
    }

    private static void AssertDomain(string relative, params string[] expected)
    {
        string directory = Path.Combine(SourceRoot, relative.Replace('/', Path.DirectorySeparatorChar));
        string[] actual = [.. ProjectFiles(directory)
            .Select(project => Path.GetRelativePath(directory, DirectoryOf(project)))
            .Select(relative => relative.Split(Path.DirectorySeparatorChar)[0])
            .Where(name => name != ".")
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];
        string[] want = [.. expected.Order(StringComparer.Ordinal)];

        Assert.True(
            want.SequenceEqual(actual, StringComparer.Ordinal),
            $"{directory} 的子目录与结构文档不一致，见 docs/dev/architecture/functional-boundary/index.md。实际：{string.Join('、', actual)}");
    }

    private static string[] Segments(string project) =>
        Path.GetRelativePath(SourceRoot, DirectoryOf(project))
            .Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);

    private static string DocumentSlug(string project) =>
        string.Join(
            '-',
            project.Split('.').Select(segment =>
                MyRegex().Replace(segment, "-").ToLowerInvariant()));

    private static string ExpectedSourceProjectName(string project)
    {
        string relative = Path.GetRelativePath(SourceRoot, DirectoryOf(project));
        string[] segments = relative.Split(
            Path.DirectorySeparatorChar,
            StringSplitOptions.RemoveEmptyEntries);
        if (segments[^1] == "Core")
        {
            segments = segments[..^1];
        }

        // Entry 与 Engine 是分层分组目录，不进入项目名。
        if (segments.Length >= 2
            && segments[0] == "Kuroe"
            && segments[1] is "Entry" or "Engine")
        {
            segments = [segments[0], .. segments[2..]];
        }

        return string.Join('.', segments);
    }

    [GeneratedRegex("(?<!^)(?=[A-Z])")]
    private static partial Regex MyRegex();
}