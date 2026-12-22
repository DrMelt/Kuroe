using Xunit;
using static Kuroe.Architecture.Tests.Support.RepositoryLayout;

namespace Kuroe.Architecture.Tests;

/// <summary>仓库与测试工程结构：InternalsVisibleTo 指向、共享测试工程引用、编译集成测试归属。</summary>
public sealed class RepositoryStructureTests
{
    [Fact(DisplayName = "InternalsVisibleTo 只指向对应测试程序集")]
    public void InternalsVisibleToOnlyTargetsTheMatchingTestAssembly()
    {
        foreach (string project in ProjectFiles(SourceRoot))
        {
            string expected = $"{Path.GetFileNameWithoutExtension(project)}.Tests";

            foreach (string target in InternalsVisibleTo(project))
            {
                Assert.Equal(expected, target);
            }
        }
    }

    [Fact(DisplayName = "共享测试项目只引用共享源码与工具内核")]
    public void SharedTestProjectsReferenceOnlySharedSourceAndToolKernel()
    {
        IReadOnlyList<string> projects = [.. ProjectFiles(TestsRoot).Where(IsSharedTestProject)];

        Assert.NotEmpty(projects);
        foreach (string project in projects)
        {
            IReadOnlyList<string> references = [.. ProjectReferences(project)
                .Where(reference => IsUnder(reference, SourceRoot))];
            IReadOnlyList<string> allowed = SharedDirectories(project);

            Assert.NotEmpty(references);
            Assert.All(references, reference =>
                Assert.True(
                    allowed.Any(directory => IsUnder(reference, directory)),
                    $"{Path.GetFileName(project)} 引用了共享源码之外的 {reference}。"));
        }
    }

    [Fact(DisplayName = "编译集成测试不引用宿主")]
    public void CompilationIntegrationTestsStayOutOfTheHost()
    {
        IReadOnlyList<string> projects = [.. ProjectFiles(TestsRoot).Where(IsCompilationIntegrationTestProject)];

        Assert.NotEmpty(projects);
        foreach (string project in projects)
        {
            IReadOnlyList<string> references = ProjectReferences(project);

            Assert.NotEmpty(references);
            Assert.DoesNotContain(references, reference =>
                IsUnder(reference, Path.Combine(KuroeRoot, "Engine", "Host", "Composition", "Core")));
            Assert.DoesNotContain(references, reference =>
                IsUnder(reference, Path.Combine(KuroeRoot, "Engine", "Host", "Assistant")));
        }
    }

    [Fact(DisplayName = "测试应用共享包集中声明")]
    public void TestAppPackagesAreDeclaredOnceForAllTestProjects()
    {
        string shared = Path.Combine(TestsRoot, "Directory.Build.props");
        string supportRoot = Path.Combine(TestsRoot, "Support");
        string[] packages =
        [
            "xunit.v3",
            "Microsoft.Testing.Extensions.TrxReport",
            "Microsoft.Testing.Extensions.CodeCoverage",
        ];

        Assert.True(File.Exists(shared), "测试应用共享包应在 Tests/Directory.Build.props 声明。");
        IReadOnlyList<string> declared = PackageReferences(shared);
        Assert.All(packages, package => Assert.Contains(package, declared));

        IReadOnlyList<string> applications = [.. ProjectFiles(TestsRoot)
            .Where(project => !IsUnder(project, supportRoot))];
        Assert.NotEmpty(applications);
        Assert.All(applications, project =>
        {
            IReadOnlyList<string> references = PackageReferences(project);

            Assert.All(packages, package => Assert.False(
                references.Contains(package, StringComparer.Ordinal),
                $"{Path.GetFileName(project)} 重复声明了共享包 {package}。"));
        });

        IReadOnlyList<string> support = [.. ProjectFiles(TestsRoot)
            .Where(project => IsUnder(project, supportRoot))];
        Assert.NotEmpty(support);
        Assert.All(support, project =>
        {
            IReadOnlyList<string> references = PackageReferences(project);

            Assert.All(packages, package => Assert.False(
                references.Contains(package, StringComparer.Ordinal),
                $"{Path.GetFileName(project)} 是测试支持库，不应声明测试运行器包 {package}。"));
        });
    }

    private static bool IsSharedTestProject(string project) =>
        Path.GetRelativePath(TestsRoot, DirectoryOf(project))
            .Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries)
            .Contains("Contract", StringComparer.Ordinal);

    private static List<string> SharedDirectories(string project)
    {
        string[] segments = Path.GetRelativePath(TestsRoot, DirectoryOf(project))
            .Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
        if (segments[0] == "Unit")
        {
            segments = segments[1..];
        }

        List<string> directories = [];
        string[] area = segments[0] == "Kuroe" ? segments[..2] : segments[..1];
        string component = Path.Combine([SourceRoot, .. area]);
        foreach (string directory in Directory.EnumerateDirectories(component, "Contract", SearchOption.AllDirectories))
        {
            if (!IsBuildOutput(directory))
            {
                directories.Add(directory);
            }
        }

        // 执行、任务与表现的共享契约是中性基础层，任何共享层都可引用
        // 流程描述与图模型的共享层是跨流程的中性契约，共享测试可直接使用
        foreach (string neutral in new[] { "Execution", "TaskModel", "Presentation" })
        {
            string contracts = Path.Combine(KernelRoot, neutral);
            if (Directory.Exists(contracts))
            {
                directories.AddRange(Directory
                    .EnumerateDirectories(contracts, "Contract", SearchOption.AllDirectories)
                    .Where(directory => !IsBuildOutput(directory)));
            }
        }

        // 宿主共享契约提供路径规则与宿主视图，任何共享层都可引用
        string platform = Path.Combine(KuroeRoot, "Engine", "Host", "Platform");
        if (Directory.Exists(platform))
        {
            directories.Add(platform);
        }

        string description = Path.Combine(KuroeRoot, "Engine", "FlowDescription");
        if (Directory.Exists(description))
        {
            directories.AddRange(Directory
                .EnumerateDirectories(description, "Contract", SearchOption.AllDirectories)
                .Where(directory => !IsBuildOutput(directory)));
        }

        foreach (string relative in new[]
        {
            Path.Combine("Catalog", "Contract"),
            Path.Combine("Graph", "Contract"),
            Path.Combine("Record", "Contract"),
        })
        {
            string directory = Path.Combine(KuroeRoot, "Engine", "Flow", relative);
            if (Directory.Exists(directory))
            {
                directories.Add(directory);
            }
        }

        string sourceDirectory = Path.Combine([SourceRoot, .. segments]);
        if (!directories.Contains(sourceDirectory, StringComparer.Ordinal))
        {
            directories.Add(sourceDirectory);
        }

        return directories;
    }

    private static bool IsCompilationIntegrationTestProject(string project)
    {
        string[] segments = Path.GetRelativePath(TestsRoot, project)
            .Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
        string name = Path.GetFileNameWithoutExtension(project);

        return name.EndsWith(".Compilation.Integration.Tests", StringComparison.Ordinal)
            || segments.Contains("Compilation", StringComparer.Ordinal)
                && segments.Contains("Integration", StringComparer.Ordinal);
    }
}
