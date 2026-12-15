using ErrorOr;
using Kuroe.Flow.Compilation;
using Kuroe.FlowDescription.Compilation;
using Kuroe.FlowDescription.Compilation.NodeType;
using Kuroe.FlowDescription.Description.Contract;
using Kuroe.FlowDescription.Json;
using Kuroe.FlowDescription.Semantics;
using Kuroe.Host.Ability.Node.Container;

using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Host.Ability.Node.Llm;
using Kuroe.Host.Composition.Tests.Support;
using Kuroe.Host.FlowIntegration.Library;
using Kuroe.Host.FlowIntegration.Library.FileSystem;
using Kuroe.Host.FlowIntegration.GraphFlow;
using Xunit;
using Kuroe.FlowDescription.Compilation.Library;

namespace Kuroe.Host.Composition.Tests.Workflow.Flow;

/// <summary>流程库按流程隔离编译：不支持的节点只让所在流程不可用。</summary>
public sealed class FlowLibraryTests
{
    [Fact(DisplayName = "加载保留可编译流程并报告不可用")]
    public void LoadKeepsCompilableFlowsAndReportsUnavailable()
    {
        WithLibrary((store, descriptionCompiler, compiler) =>
        {
            FlowLibrary library = FlowLibrary.Create(store, descriptionCompiler).ThrowIfError();
            GraphFlowCatalog catalog = new(library, compiler);

            Assert.Contains(catalog.All(), flow => flow.Name.Value == "可运行");
            FlowFailure failure = Assert.Single(library.Failures);
            Assert.Equal("待输入", failure.Name.Value);
            Assert.Contains(failure.Errors, error => error.Description.Contains("未注册", StringComparison.Ordinal));
            Assert.True(catalog.FindCompiled(new FlowName("待输入")).IsError);
        });
    }

    [Fact(DisplayName = "整份文档编译失败按名查询返回文档级错误")]
    public void WholeDocumentFailureIsReportedOnLookup()
    {
        WithLibrary((store, descriptionCompiler, compiler) =>
        {
            IReadOnlyList<FlowEntry> flows = new JsonFlowFormat().Read(Mixed).ThrowIfError();
            FlowDescriptionSet document = new([], [flows[0], flows[0]]);
            GraphFlowCatalog catalog = new(new FixedLibrary(document), compiler);
            FlowName name = new("可运行");

            Assert.NotEmpty(catalog.DocumentErrors);
            Assert.Empty(catalog.All());
            Assert.Empty(catalog.Failures);
            var found = catalog.FindCompiled(name);
            Assert.True(found.IsError);
            Assert.Contains(
                found.ErrorsOrEmptyList,
                error => error.Description.Contains("流程名重复", StringComparison.Ordinal));
        });
    }

    private sealed class FixedLibrary(FlowDescriptionSet document) : IFlowLibrary
    {
        public FlowDescriptionSet Document => document;

        public IReadOnlyList<FlowFailure> Failures => [];

        public ErrorOr<FlowImport> Import(string source) => throw new NotSupportedException();

        public ErrorOr<FlowImport> ImportText(string relativePath, string text) => throw new NotSupportedException();

        public ErrorOr<Success> Reload() => throw new NotSupportedException();
    }

    private static void WithLibrary(Action<FlowStore, FlowDescriptionCompiler, IFlowCompiler> check) =>
        WithLibraryFiles((store, descriptionCompiler, compiler, _, _) =>
            check(store, descriptionCompiler, compiler));

    private static void WithLibraryFiles(
        Action<FlowStore, FlowDescriptionCompiler, IFlowCompiler, TestSupport.InMemoryWorkspaceFiles, string> check)
    {
        string root = Path.Combine(Path.GetTempPath(), $"kuroe-isolation-{Guid.NewGuid():N}");
        string config = Path.Combine(root, ".kuroe");
        string flowsFile = Path.Combine(config, "flows.flow.json");
        TestSupport.InMemoryWorkspaceFiles files = new();
        files.AddFile(flowsFile, Mixed);

        NodeTypeDescriptionRegistry types = new();
        ContainerNodeTypeDescriptions.RegisterInto(types);
        LlmNodeTypeDescriptions.RegisterInto(types);
        FlowSemanticsAnalyzer semantics = new();
        FlowDescriptionCompiler descriptionCompiler = new(
            types,
            new NodeLibraryExpander(),
            semantics);
        FlowCompilation compiler = new(descriptionCompiler, new FlowGraphCompiler(semantics));
        JsonNodeFormat nodeFormat = new();
        JsonFlowFormat flowFormat = new();
        FlowStore store = new(
            config,
            root,
            nodeFormat,
            flowFormat,
            files);

        check(store, descriptionCompiler, compiler, files, root);
    }

    private const string Mixed = """
        {
          "Flows": [
            {
              "Name": "可运行",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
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
            },
            {
              "Name": "待输入",
              "Ports": [{ "Name": "目标", "Type": "Text" }],
              "Root": {
                "Name": "收话",
                "Kind": "Input",
                "Parameters": { "Question": "请补充背景" },
                "Outputs": [ { "Name": "回答", "Type": "Text" } ],
                "From": [ { "目标": "@目标" } ]
              }
            }
          ]
        }
        """;
}
