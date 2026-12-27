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

    [Fact(DisplayName = "结构文档与源目录树一致")]
    public void StructureDocumentsMirrorSourceDirectories()
    {
        string boundaryRoot = BoundaryRoot();
        Dictionary<string, string> projects = ProjectFiles(SourceRoot)
            .ToDictionary(project => Path.GetFileNameWithoutExtension(project), project => project);
        HashSet<string> allDirectories = ["", .. DirectoriesUnderSource(projects.Values)];
        HashSet<string> expectedDocuments = ["index.md"];
        foreach (string directory in allDirectories)
        {
            if (directory.Length == 0 || DirectChildDirectories(directory, allDirectories).Count >= 2)
            {
                expectedDocuments.Add(Path.Combine(
                    StructureDirectory(directory),
                    "index.md"));
            }
        }

        string[] actualDocuments = [.. Directory
            .EnumerateFiles(boundaryRoot, "*.md", SearchOption.AllDirectories)
            .Where(file => Path.GetFileName(file) == "index.md")
            .Select(file => Path.GetRelativePath(boundaryRoot, file))
            .Order(StringComparer.Ordinal)];
        Assert.Equal(expectedDocuments.Order(StringComparer.Ordinal), actualDocuments);

        foreach (string directory in allDirectories)
        {
            string relativeDocument = directory.Length == 0
                ? "index.md"
                : Path.Combine(StructureDirectory(directory), "index.md");
            if (expectedDocuments.Contains(relativeDocument))
            {
                AssertStructureDoc(
                    directory,
                    Path.Combine(boundaryRoot, relativeDocument),
                    allDirectories,
                    projects,
                    boundaryRoot);
            }
        }
    }

    [Fact(DisplayName = "边界文档与源项目一一对应")]
    public void BoundaryDocumentsMatchSourceProjects()
    {
        string boundaryRoot = BoundaryRoot();
        string[] documented =
        [
            .. Directory
                .EnumerateFiles(boundaryRoot, "*.md", SearchOption.AllDirectories)
                .Where(file => Path.GetFileName(file) != "index.md")
                .Select(file => Path.GetRelativePath(boundaryRoot, file))
                .Order(StringComparer.Ordinal),
        ];
        string[] expected =
        [
            .. ProjectFiles(SourceRoot)
                .Select(project => Path.Combine(
                    StructureDirectory(RelativeSourceDirectory(project)),
                    DocumentSlug(Path.GetFileNameWithoutExtension(project)) + ".md"))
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

    private static string BoundaryRoot() => Path.Combine(
        Root,
        "docs",
        "dev",
        "architecture",
        "functional-boundary");

    private static void AssertStructureDoc(
        string directory,
        string doc,
        HashSet<string> allDirectories,
        Dictionary<string, string> projects,
        string boundaryRoot)
    {
        string text = File.ReadAllText(doc);
        string expectedTitle = directory.Length == 0 ? "项目结构" : directory;
        Assert.True(
            text.StartsWith($"# {expectedTitle}\n", StringComparison.Ordinal),
            $"{doc} 的标题应为 {expectedTitle}。");

        Dictionary<string, string> nodeByPath = [];
        foreach (Match match in MermaidNode().Matches(text))
        {
            string id = match.Groups[1].Value;
            string path = match.Groups[2].Value;
            Assert.True(nodeByPath.TryAdd(path, id), $"{doc} 的节点目录 {path} 重复。");
            Assert.Equal(Path.GetFileName(path), id);
        }

        string[] children =
        [
            .. DirectChildDirectories(directory, allDirectories)
                .Order(StringComparer.Ordinal),
        ];
        Assert.Equal(
            [.. children],
            [.. nodeByPath.Keys.Order(StringComparer.Ordinal)]);

        Dictionary<string, string> nodeByProjectDirectory = [];
        foreach (string project in projects.Values)
        {
            string projectDirectory = RelativeSourceDirectory(project);
            if (directory.Length != 0
                && !projectDirectory.Equals(directory, StringComparison.Ordinal)
                && !projectDirectory.StartsWith(
                    directory + Path.DirectorySeparatorChar,
                    StringComparison.Ordinal))
            {
                continue;
            }

            string child = children.Single(candidate =>
                projectDirectory.Equals(candidate, StringComparison.Ordinal)
                || projectDirectory.StartsWith(
                    candidate + Path.DirectorySeparatorChar,
                    StringComparison.Ordinal));
            nodeByProjectDirectory[projectDirectory] = nodeByPath[child];
        }

        HashSet<(string From, string To)> expectedEdges = [];
        foreach (string project in projects.Values)
        {
            if (!nodeByProjectDirectory.TryGetValue(
                RelativeSourceDirectory(project),
                out string? from))
            {
                continue;
            }

            foreach (string reference in ProjectReferences(project))
            {
                if (!nodeByProjectDirectory.TryGetValue(
                    RelativeSourceDirectory(reference),
                    out string? to))
                {
                    continue;
                }

                if (!from.Equals(to, StringComparison.Ordinal))
                {
                    expectedEdges.Add((from, to));
                }
            }
        }

        HashSet<(string From, string To)> actualEdges =
        [
            .. MermaidEdge().Matches(text)
                .Select(match => (match.Groups[1].Value, match.Groups[2].Value)),
        ];
        Assert.Equal(
            expectedEdges
                .OrderBy(edge => edge.From, StringComparer.Ordinal)
                .ThenBy(edge => edge.To, StringComparer.Ordinal),
            actualEdges
                .OrderBy(edge => edge.From, StringComparer.Ordinal)
                .ThenBy(edge => edge.To, StringComparer.Ordinal));

        foreach (string child in children)
        {
            string display = Path.GetFileName(child);
            string childDoc = Path.Combine(boundaryRoot, StructureDirectory(child), "index.md");
            if (File.Exists(childDoc))
            {
                string expectedLine = $"| {display} |  | [{display}]({RelativeLink(doc, childDoc)}) |";
                Assert.Contains(expectedLine, text, StringComparison.Ordinal);
                continue;
            }

            foreach (string project in projects.Values
                .Where(project => IsUnder(project, Path.Combine(SourceRoot, child)))
                .Order(StringComparer.Ordinal))
            {
                string name = Path.GetFileNameWithoutExtension(project);
                string path = Path.Combine(
                    boundaryRoot,
                    StructureDirectory(RelativeSourceDirectory(project)),
                    DocumentSlug(name) + ".md");
                string row =
                    $"| {display} | `{name}` | [{DocumentSlug(name)}]({RelativeLink(doc, path)}) |";
                Assert.Contains(row, text, StringComparison.Ordinal);
            }
        }
    }

    private static IReadOnlyList<string> DirectoriesUnderSource(IEnumerable<string> projects)
    {
        HashSet<string> directories = [];
        foreach (string project in projects)
        {
            string relative = RelativeSourceDirectory(project);
            string[] segments = relative.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 1; i <= segments.Length; i++)
            {
                directories.Add(string.Join(Path.DirectorySeparatorChar, segments[..i]));
            }
        }

        return [.. directories.Order(StringComparer.Ordinal)];
    }

    private static HashSet<string> DirectChildDirectories(string directory, IEnumerable<string> allDirectories)
    {
        string prefix = directory.Length == 0
            ? string.Empty
            : directory + Path.DirectorySeparatorChar;
        return
        [
            .. allDirectories
                .Where(candidate => candidate.Length > 0
                    && (directory.Length == 0 || candidate.StartsWith(prefix, StringComparison.Ordinal))
                    && !candidate.Equals(directory, StringComparison.Ordinal))
                .Select(candidate => candidate[prefix.Length..].Split(Path.DirectorySeparatorChar)[0])
                .Select(first => Path.Combine(prefix, first))
                .Distinct(StringComparer.Ordinal),
        ];
    }

    private static string RelativeSourceDirectory(string project) =>
        Path.GetRelativePath(SourceRoot, DirectoryOf(project));

    private static string StructureDirectory(string relative) =>
        string.Join(
            Path.DirectorySeparatorChar,
            relative.Length == 0
                ? []
                : relative.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries)
                    .Select(segment => MyRegex().Replace(segment, "-").ToLowerInvariant()));

    private static string RelativeLink(string fromFile, string toFile) =>
        Path.GetRelativePath(DirectoryOf(fromFile), toFile).Replace(Path.DirectorySeparatorChar, '/');

    [GeneratedRegex(@"^\s+(\w+)\[""[^""]+<br>([^""]+)""\]$", RegexOptions.Multiline)]
    private static partial Regex MermaidNode();

    [GeneratedRegex(@"^\s+(\w+)\s+-->\s+(\w+)$", RegexOptions.Multiline)]
    private static partial Regex MermaidEdge();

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