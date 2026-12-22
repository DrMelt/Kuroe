using Xunit;
using static Kuroe.Architecture.Tests.Support.RepositoryLayout;

namespace Kuroe.Architecture.Tests;

/// <summary>Kernel 区域整体约束：工程只引 Kernel 与文件访问契约，Input 模块只依赖 Kernel 契约。</summary>
public sealed class KernelAreaTests
{
    [Fact(DisplayName = "Kernel 项目只引用 Kernel 与文件访问契约")]
    public void KernelProjectsReferenceOnlyKernelAndFileContracts()
    {
        IReadOnlyList<string> projects = [.. ProjectFiles(KernelRoot)];
        string filesShared = Path.Combine(SourceRoot, "FileSystem", "Contract");

        Assert.NotEmpty(projects);
        foreach (string project in projects)
        {
            foreach (string reference in ProjectReferences(project))
            {
                Assert.True(
                    IsUnder(reference, KernelRoot) || IsUnder(reference, filesShared),
                    $"{Path.GetFileName(project)} 引用了 Kernel 之外的 {reference}。");
            }
        }
    }

    [Fact(DisplayName = "输入项目只引用 Kernel 契约")]
    public void InputProjectsReferenceOnlyKernelContracts()
    {
        string input = Path.Combine(KernelRoot, "Input");
        string shared = Path.Combine(input, "Contract", "Kuroe.Kernel.Input.Contract.csproj");
        string runtime = Path.Combine(input, "Runtime", "Kuroe.Kernel.Input.Runtime.csproj");
        string tasks = Path.Combine(KernelRoot, "TaskModel", "Contract");
        string sharedProject = Path.Combine(input, "Contract");

        Assert.Equal([Path.Combine(tasks, "Kuroe.Kernel.TaskModel.Contract.csproj")], ProjectReferences(shared));
        Assert.Equal(
            [Path.Combine(sharedProject, "Kuroe.Kernel.Input.Contract.csproj"), Path.Combine(tasks, "Kuroe.Kernel.TaskModel.Contract.csproj")],
            ProjectReferences(runtime));
    }

    [Fact(DisplayName = "输入项目不含流程实现")]
    public void InputProjectsStayFreeOfFlowImplementation()
    {
        string input = Path.Combine(KernelRoot, "Input");
        string[] forbidden =
        [
            Path.Combine(KuroeRoot, "Engine", "Flow"),
            Path.Combine(AbilityRoot, "Node"),
            Path.Combine(KernelRoot, "Execution"),
            Path.Combine(KernelRoot, "Control"),
            Path.Combine(KernelRoot, "TaskModel", "Runtime"),
        ];

        Assert.NotEmpty(ProjectFiles(input));
        foreach (string project in ProjectFiles(input))
        {
            Assert.DoesNotContain(
                ProjectReferences(project),
                reference => forbidden.Any(directory => IsUnder(reference, directory)));
        }
    }
}
