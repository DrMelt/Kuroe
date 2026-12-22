using Xunit;
using static Kuroe.Architecture.Tests.Support.RepositoryAssertions;
using static Kuroe.Architecture.Tests.Support.RepositoryLayout;

namespace Kuroe.Architecture.Tests;

/// <summary>流程描述边界：描述、定义与编译三个共享层逐层依赖，JSON 层只依赖描述层。</summary>
public sealed class FlowDescriptionBoundaryTests
{
    private static readonly string DescriptionShared =
        Path.Combine(KuroeRoot, "Engine", "FlowDescription", "Description", "Contract");

    private static readonly string DefinitionShared =
        Path.Combine(KuroeRoot, "Engine", "FlowDescription", "Definition", "Contract");

    private static readonly string CompilationShared =
        Path.Combine(KuroeRoot, "Engine", "FlowDescription", "Compilation", "Contract");

    private static readonly string SemanticsShared =
        Path.Combine(KuroeRoot, "Engine", "FlowDescription", "Semantics", "Contract");

    private static readonly string Semantics =
        Path.Combine(KuroeRoot, "Engine", "FlowDescription", "Semantics", "Core");

    private static readonly string Tasks = Path.Combine(KernelRoot, "TaskModel", "Contract");

    [Fact(DisplayName = "流程描述共享层只引用任务契约")]
    public void DescriptionSharedReferencesOnlyTaskContracts()
    {
        string project = Project(DescriptionShared, "Kuroe.FlowDescription.Description.Contract.csproj");

        ReferencesStayUnder(project, "Kuroe.FlowDescription.Description.Contract", "任务契约", Tasks);
    }

    [Fact(DisplayName = "流程定义共享层只引用描述共享层与任务契约")]
    public void DefinitionSharedReferencesOnlyDescriptionSharedAndTaskContracts()
    {
        string project = Project(DefinitionShared, "Kuroe.FlowDescription.Definition.Contract.csproj");

        ReferencesStayUnder(
            project,
            "Kuroe.FlowDescription.Definition.Contract",
            "描述共享层与任务契约",
            DescriptionShared,
            Tasks);
    }

    [Fact(DisplayName = "流程描述编译共享层只引用描述与定义共享层")]
    public void CompilationSharedReferencesOnlyDescriptionAndDefinitionShared()
    {
        string project = Project(CompilationShared, "Kuroe.FlowDescription.Compilation.Contract.csproj");

        ReferencesStayUnder(
            project,
            "Kuroe.FlowDescription.Compilation.Contract",
            "描述、定义、语义共享层与任务契约",
            DescriptionShared,
            DefinitionShared,
            SemanticsShared,
            Tasks);
    }

    [Fact(DisplayName = "流程描述编译层只引用三个共享层与任务契约")]
    public void FlowDescriptionCompilationReferencesOnlySharedDescriptionLayers()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Engine", "FlowDescription",
            "Compilation",
            "Core",
            "Kuroe.FlowDescription.Compilation.csproj");
        string flow = Path.Combine(KuroeRoot, "Engine", "Flow");
        string maf = Path.Combine(KuroeRoot, "Engine", "Maf");

        ReferencesStayUnder(
            project,
            "Kuroe.FlowDescription.Compilation",
            "描述、定义、语义共享、编译共享层与任务契约",
            DescriptionShared,
            DefinitionShared,
            SemanticsShared,
            CompilationShared,
            Tasks);
        ReferencesExclude(project, "Kuroe.FlowDescription.Compilation", "流程与 MAF 区域", flow, maf);
    }

    [Fact(DisplayName = "流程语义共享层只引用定义共享层与任务契约")]
    public void SemanticsSharedReferencesOnlyDefinitionSharedAndTaskContracts()
    {
        string project = Project(SemanticsShared, "Kuroe.FlowDescription.Semantics.Contract.csproj");

        ReferencesStayUnder(
            project,
            "Kuroe.FlowDescription.Semantics.Contract",
            "定义共享层与任务契约",
            DefinitionShared,
            Tasks);
    }

    [Fact(DisplayName = "流程语义层只引用定义与语义共享层")]
    public void SemanticsReferencesOnlySharedDefinitionLayers()
    {
        string project = Project(Semantics, "Kuroe.FlowDescription.Semantics.csproj");

        ReferencesStayUnder(
            project,
            "Kuroe.FlowDescription.Semantics",
            "定义、语义共享层与任务契约",
            DefinitionShared,
            SemanticsShared,
            Tasks);
    }

    [Fact(DisplayName = "流程描述 JSON 共享层只引用描述共享层")]
    public void FlowDescriptionJsonSharedReferencesOnlyDescriptionShared()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Engine", "FlowDescription",
            "Json",
            "Contract",
            "Kuroe.FlowDescription.Json.Contract.csproj");

        ReferencesStayUnder(project, "流程描述 JSON 共享层", "描述共享层", DescriptionShared);
    }

    [Fact(DisplayName = "流程描述 JSON 层只引用描述共享层与格式契约")]
    public void FlowDescriptionJsonReferencesOnlyDescriptionSharedAndFormatContracts()
    {
        string project = Path.Combine(
            KuroeRoot,
            "Engine", "FlowDescription",
            "Json",
            "Core",
            "Kuroe.FlowDescription.Json.csproj");
        string jsonShared = Path.Combine(KuroeRoot, "Engine", "FlowDescription", "Json", "Contract");
        string flow = Path.Combine(KuroeRoot, "Engine", "Flow");
        string serialization = Path.Combine(KernelRoot, "Serialization", "Contract");
        string definition = DefinitionShared;

        ReferencesStayUnder(
            project,
            "流程描述 JSON 层",
            "描述共享层与内核契约",
            DescriptionShared,
            jsonShared,
            Tasks,
            serialization);
        ReferencesExclude(project, "流程描述 JSON 层", "定义共享层与流程区域", definition, flow);
    }

    private static string Project(string directory, string name) => Path.Combine(directory, name);
}