using ErrorOr;
using FileSystem.Contract;
using Kuroe.Flow.Compilation;
using Kuroe.Host.FlowIntegration.Library;
using Kuroe.Host.FlowIntegration.Library.FileSystem;
using Kuroe.Host.FlowIntegration.GraphFlow;
using Kuroe.FlowDescription.Compilation;
using Kuroe.FlowDescription.Compilation.Library;
using Kuroe.FlowDescription.Compilation.NodeType;
using Kuroe.FlowDescription.Json;
using Kuroe.FlowDescription.Semantics;
using Kuroe.Host.Ability.Node.Container;
using Kuroe.Host.Ability.Node.Llm;
using Kuroe.Host.Composition.Tests.Support;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Composition.Tests.Workflow.Flow;

/// <summary>配置目录的流程文件发现、跨文件冲突、安装导入与重新加载。</summary>
public sealed class FlowLibraryFilesTests
{
    [Fact(DisplayName = "多级目录按相对路径顺序加载，非匹配后缀被忽略")]
    public void NestedFilesLoadInPathOrder()
    {
        Fixture fixture = Create();
        fixture.Files.AddFile(Path.Combine(fixture.Config, "nodes", "library.node.json"), NodeFile);
        fixture.Files.AddFile(Path.Combine(fixture.Config, "flows", "z.flow.json"), Flow("目标"));
        fixture.Files.AddFile(Path.Combine(fixture.Config, "flows", "a.flow.json"), Flow("成员"));
        fixture.Files.AddFile(Path.Combine(fixture.Config, "flows", "ignored.json"), Flow("忽略"));

        GraphFlowCatalog catalog = Catalog(fixture);

        Assert.Equal(["成员", "目标"], catalog.All().Select(flow => flow.Name.Value));
    }

    [Fact(DisplayName = "重解析点文件不参与加载")]
    public void ReparsePointFileIsSkipped()
    {
        Fixture fixture = Create();
        string file = Path.Combine(fixture.Config, "a.flow.json");
        fixture.Files.AddFile(file, Flow("成员"));
        fixture.Files.SetFacts(file, new FileFacts(
            0,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            FileAttributes.ReparsePoint));

        Assert.Empty(Catalog(fixture).All());
    }

    [Fact(DisplayName = "导入拒绝覆盖重解析点目标")]
    public void ImportRejectsAReparsePointTarget()
    {
        Fixture fixture = Create();
        string target = Path.Combine(fixture.Config, "a.flow.json");
        fixture.Files.AddFile(target, Flow("旧"));
        fixture.Files.SetFacts(target, new FileFacts(
            0,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            FileAttributes.ReparsePoint));
        fixture.Files.AddFile(Path.Combine(fixture.Root, "a.flow.json"), Flow("成员"));
        FlowLibrary library = fixture.Build().ThrowIfError();

        ErrorOr<FlowImport> imported = library.Import("a.flow.json");

        Assert.True(imported.IsError);
        Assert.Contains(imported.ErrorsOrEmptyList, error => error.Code == FlowErrorCodes.FlowRead);
    }

    [Fact(DisplayName = "跨文件流程名重复在加载时拒绝")]
    public void DuplicateFlowNameAcrossFilesIsRejected()
    {
        Fixture fixture = Create();
        fixture.Files.AddFile(Path.Combine(fixture.Config, "a.flow.json"), Flow("重复"));
        fixture.Files.AddFile(Path.Combine(fixture.Config, "b.flow.json"), Flow("重复"));

        ErrorOr<FlowLibrary> library = fixture.Build();

        Assert.True(library.IsError);
        Assert.Contains(library.ErrorsOrEmptyList, error => error.Code == FlowErrorCodes.FlowName);
        Assert.Contains(library.ErrorsOrEmptyList, error => error.Description.Contains("a.flow.json"));
        Assert.Contains(library.ErrorsOrEmptyList, error => error.Description.Contains("b.flow.json"));
    }

    [Fact(DisplayName = "跨文件节点名重复在加载时拒绝")]
    public void DuplicateNodeNameAcrossFilesIsRejected()
    {
        Fixture fixture = Create();
        fixture.Files.AddFile(Path.Combine(fixture.Config, "a.node.json"), NodeFile);
        fixture.Files.AddFile(Path.Combine(fixture.Config, "b.node.json"), NodeFile);

        ErrorOr<FlowLibrary> library = fixture.Build();

        Assert.True(library.IsError);
        Assert.Contains(library.ErrorsOrEmptyList, error => error.Code == FlowErrorCodes.FlowEntry);
    }

    [Fact(DisplayName = "导入外部文件安装到配置目录并重新装配")]
    public void ImportInstallsAnExternalFile()
    {
        Fixture fixture = Create();
        fixture.Files.AddFile(Path.Combine(fixture.Root, "flow.flow.json"), Flow("成员"));
        FlowLibrary library = fixture.Build().ThrowIfError();

        FlowImport imported = library.Import("flow.flow.json").ThrowIfError();

        Assert.True(fixture.Files.FileExists(Path.Combine(fixture.Config, "flow.flow.json")));
        Assert.EndsWith("flow.flow.json", imported.Target);
        Assert.Contains("新增文件 flow.flow.json", imported.Notes);
        Assert.Contains(new GraphFlowCatalog(library, fixture.Compiler).All(), flow => flow.Name.Value == "成员");
    }

    [Fact(DisplayName = "导入跨文件同名流程被拒绝且不写入")]
    public void ImportRejectsACrossFileConflict()
    {
        Fixture fixture = Create();
        fixture.Files.AddFile(Path.Combine(fixture.Config, "a.flow.json"), Flow("重复"));
        fixture.Files.AddFile(Path.Combine(fixture.Root, "b.flow.json"), Flow("重复"));
        FlowLibrary library = fixture.Build().ThrowIfError();

        ErrorOr<FlowImport> imported = library.Import("b.flow.json");

        Assert.True(imported.IsError);
        Assert.Contains(imported.ErrorsOrEmptyList, error => error.Code == FlowErrorCodes.FlowName);
        Assert.False(fixture.Files.FileExists(Path.Combine(fixture.Config, "b.flow.json")));
        Assert.Single(new GraphFlowCatalog(library, fixture.Compiler).All());
    }

    [Fact(DisplayName = "导入拒绝不匹配后缀的文件")]
    public void ImportRejectsAWrongSuffix()
    {
        Fixture fixture = Create();
        fixture.Files.AddFile(Path.Combine(fixture.Root, "flow.json"), Flow("成员"));
        FlowLibrary library = fixture.Build().ThrowIfError();

        ErrorOr<FlowImport> imported = library.Import("flow.json");

        Assert.True(imported.IsError);
        Assert.Contains(imported.ErrorsOrEmptyList, error => error.Code == FlowErrorCodes.FlowFormat);
        Assert.False(fixture.Files.FileExists(Path.Combine(fixture.Config, "flow.json")));
    }

    [Fact(DisplayName = "重新加载读取外部编辑与删除")]
    public void ReloadReadsExternalEditsAndDeletions()
    {
        Fixture fixture = Create();
        string file = Path.Combine(fixture.Config, "a.flow.json");
        fixture.Files.AddFile(file, Flow("成员"));
        FlowLibrary library = fixture.Build().ThrowIfError();
        GraphFlowCatalog catalog = new(library, fixture.Compiler);

        fixture.Files.WriteTextAtomic(file, Flow("目标"));
        library.Reload().ThrowIfError();

        Assert.Equal(["目标"], catalog.All().Select(flow => flow.Name.Value));

        fixture.Files.DeleteFile(file);
        library.Reload().ThrowIfError();

        Assert.Empty(catalog.All());
    }

    [Fact(DisplayName = "导入替换损坏的目标文件")]
    public void ImportReplacesABrokenTargetFile()
    {
        Fixture fixture = Create();
        string target = Path.Combine(fixture.Config, "a.flow.json");
        fixture.Files.AddFile(Path.Combine(fixture.Root, "a.flow.json"), Flow("成员"));
        FlowLibrary library = fixture.Build().ThrowIfError();
        fixture.Files.AddFile(target, "{ 非法 JSON");

        library.Import("a.flow.json").ThrowIfError();
        library.Reload().ThrowIfError();

        Assert.Contains(new GraphFlowCatalog(library, fixture.Compiler).All(), flow => flow.Name.Value == "成员");
        Assert.Contains("\"Flows\"", fixture.Files.ReadText(target));
    }

    [Fact(DisplayName = "节点文件使原本可用的流程不可用时拒绝导入")]
    public void ImportRejectsANodeFileThatBreaksAnAvailableFlow()
    {
        Fixture fixture = Create();
        string nodes = Path.Combine(fixture.Config, "a.node.json");
        fixture.Files.AddFile(nodes, NodeFile);
        fixture.Files.AddFile(Path.Combine(fixture.Config, "a.flow.json"), LibraryFlow);
        fixture.Files.AddFile(Path.Combine(fixture.Root, "a.node.json"), """{ "Nodes": [] }""");
        FlowLibrary library = fixture.Build().ThrowIfError();

        ErrorOr<FlowImport> imported = library.Import("a.node.json");

        Assert.True(imported.IsError);
        Assert.Contains(imported.ErrorsOrEmptyList, error => error.Code == FlowErrorCodes.FlowEntry);
        Assert.Contains("库节点", fixture.Files.ReadText(nodes));
        Assert.Contains(new GraphFlowCatalog(library, fixture.Compiler).All(), flow => flow.Name.Value == "成员");
    }

    private static GraphFlowCatalog Catalog(Fixture fixture) =>
        new(fixture.Build().ThrowIfError(), fixture.Compiler);

    private static Fixture Create()
    {
        string root = Path.Combine(Path.GetTempPath(), "kuroe-tests", "flow-library-files-tests");
        string config = Path.Combine(root, ".kuroe");
        InMemoryWorkspaceFiles files = new();
        files.AddDirectory(config);
        NodeTypeDescriptionRegistry types = new();
        ContainerNodeTypeDescriptions.RegisterInto(types);
        LlmNodeTypeDescriptions.RegisterInto(types);
        FlowSemanticsAnalyzer semantics = new();
        FlowDescriptionCompiler descriptionCompiler = new(
            types,
            new NodeLibraryExpander(),
            semantics);
        FlowCompilation compiler = new(descriptionCompiler, new FlowGraphCompiler(semantics));

        return new Fixture(root, config, files, descriptionCompiler, compiler);
    }

    private static string Flow(string name) =>
        $$"""
        {
          "Flows": [
            {
              "Name": "{{name}}",
              "Ports": [
                { "Name": "目标", "Type": "Text" },
                { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }
              ],
              "Root": {
                "Name": "实施",
                "Kind": "Llm",
                "Inputs": [
                  { "Name": "目标", "Type": "Text" },
                  { "Name": "MODEL_NAME", "Type": "Text" }
                ],
                "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                "From": [ { "目标": "@目标" } ],
                "Parameters": { "Model": "MODEL_NAME", "PromptInputs": [] }
              }
            }
          ]
        }
        """;

    private sealed record Fixture(
        string Root,
        string Config,
        InMemoryWorkspaceFiles Files,
        FlowDescriptionCompiler DescriptionCompiler,
        IFlowCompiler Compiler)
    {
        public ErrorOr<FlowLibrary> Build() =>
            FlowLibrary.Create(
                new FlowStore(Config, Root, new JsonNodeFormat(), new JsonFlowFormat(), Files),
                DescriptionCompiler);
    }

    private const string NodeFile = """
        {
          "Nodes": [
            {
              "Name": "库节点",
              "Kind": "Llm",
              "Inputs": [
                { "Name": "目标" },
                { "Name": "MODEL_NAME", "Type": "Text" }
              ],
              "Outputs": [ { "Name": "结论" } ],
              "Parameters": { "Model": "MODEL_NAME", "PromptInputs": ["目标"], "Prompt": "按目标产出结论。" }
            }
          ]
        }
        """;

    private const string LibraryFlow = """
        {
          "Flows": [
            {
              "Name": "成员",
              "Ports": [
                { "Name": "目标", "Type": "Text" },
                { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }
              ],
              "Root": {
                "Label": "执行",
                "Use": "库节点",
                "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                "From": [ { "目标": "@目标" } ]
              }
            }
          ]
        }
        """;
}