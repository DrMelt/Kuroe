using Kuroe.Kernel.Tasks.Shared;
using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Composition.Configuration.Files;
using Kuroe.FlowDescription.Definition.Shared.Flow;
using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.FlowDescription.Definition.Shared.Ports;
using Kuroe.Flow.Library;
using Xunit;

namespace Kuroe.Integration.Tests.Hosting;

/// <summary>流程文件的加载与导入：真实工作目录、同名覆盖与相对路径解析。</summary>
public sealed class FlowImportTests
{
    [Fact(DisplayName = "加载并导入自定义流程定义")]
    public void Flow_loads_and_imports_a_custom_definition()
    {
        using TestEnvironment environment = TestEnvironment.Create(SingleFunnelFlow);
        Assert.Contains(environment.FlowCatalog.All(), flow => flow.Name == new FlowName("默认"));

        string source = Path.Combine(Path.GetTempPath(), $"kuroe-flow-{Guid.NewGuid():N}.flow.json");
        Write(source, TwoCustomFlows);
        try
        {
            FlowImport imported = environment.Flows.Import(source).ThrowIfError();

            Assert.Single(imported.Flows);
            Assert.Contains(environment.FlowCatalog.All(), flow => flow.Name == new FlowName("两级"));
            IReadOnlyList<NodeSpec>? nodes = environment.FlowCatalog.Find(new FlowName("两级"))
                .ThrowIfError().RootNode.Nodes;
            Assert.NotNull(nodes);
            Assert.Equal(2, nodes.Count);
        }
        finally
        {
            File.Delete(source);
        }
    }

    [Fact(DisplayName = "输入节点挂点的环：回复回边两侧都声明 Signal，载入后类型保持，写回文件仍写 Signal")]
    public void Loop_with_input_node_loads()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        Write(Path.Combine(environment.Root, "flows.flow.json"), LoopWithInputNode);

        environment.Flows.Import("flows.flow.json").ThrowIfError();

        IReadOnlyList<NodeSpec>? rootNodes = environment.FlowCatalog.Find(new FlowName("默认"))
            .ThrowIfError().RootNode.Nodes;
        Assert.NotNull(rootNodes);

        Assert.Equal(PortTypes.Signal, rootNodes[0].Inputs.Find(new PortName("回复"))?.Type);
        Assert.Equal(PortTypes.Signal, rootNodes[1].Outputs.Find(new PortName("回复"))?.Type);

        string text = File.ReadAllText(Path.Combine(KuroePaths.At(environment.Root).ConfigDirectory, "flows.flow.json"));
        Assert.Contains("\"Type\": \"Signal\"", text);
    }

    [Fact(DisplayName = "流程名两侧空白在加载时去掉，按去空白后的名字可查到")]
    public void Flow_name_with_surrounding_spaces_is_trimmed_on_load()
    {
        using TestEnvironment environment = TestEnvironment.Create(SurroundingSpacesFlowName);

        FlowDefinition flow = Assert.Single(environment.FlowCatalog.All());
        Assert.Equal(new FlowName("默认"), flow.Name);
        Assert.True(environment.FlowCatalog.Find(new FlowName("默认")).IsSuccess);
    }

    [Fact(DisplayName = "导入按工作目录解析相对路径")]
    public void Import_resolves_a_relative_path_against_the_work_directory()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        Write(Path.Combine(environment.Root, "extra.flow.json"), ExtraFlow);

        FlowImport imported = environment.Flows.Import("extra.flow.json").ThrowIfError();

        Assert.Single(imported.Flows);
        Assert.True(Path.IsPathRooted(imported.Target), $"安装目标应是绝对路径，收到 {imported.Target}。");
    }

    [Fact(DisplayName = "导入报告新增流程")]
    public void Import_reports_new_flow()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        Write(Path.Combine(environment.Root, "extra.flow.json"), ExtraFlow);

        FlowImport imported = environment.Flows.Import("extra.flow.json").ThrowIfError();

        Assert.Contains("新增文件 extra.flow.json", imported.Notes);
        Assert.Contains("新增流程 额外", imported.Notes);
    }

    [Fact(DisplayName = "导入报告覆盖流程")]
    public void Import_reports_overwritten_flow()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        Write(Path.Combine(environment.Root, "flows.flow.json"), OverwritingFlow);

        FlowImport imported = environment.Flows.Import("flows.flow.json").ThrowIfError();

        Assert.Contains("覆盖文件 flows.flow.json", imported.Notes);
        Assert.Contains("覆盖流程 默认", imported.Notes);
    }

    [Fact(DisplayName = "导入拒绝同时含节点与流程的文件")]
    public void Import_rejects_a_file_with_both_sections()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        Write(Path.Combine(environment.Root, "both.flow.json"), """{ "Nodes": [], "Flows": [] }""");

        ErrorOr<FlowImport> imported = environment.Flows.Import("both.flow.json");

        Assert.True(imported.IsError);
        Assert.Contains(imported.ErrorsOrEmptyList,
            error => error.Description.Contains("流程文件只写 Flows", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "导入拒绝重复的流程名")]
    public void Import_rejects_duplicated_flow_names()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        Write(Path.Combine(environment.Root, "duplicated.flow.json"), DuplicateImportedFlows);

        ErrorOr<FlowImport> imported = environment.Flows.Import("duplicated.flow.json");

        Assert.True(imported.IsError);
        Assert.Contains(imported.ErrorsOrEmptyList, error => error.Description.Contains("流程名重复"));
    }

    [Fact(DisplayName = "导入保存后保持库与引用形状")]
    public void Import_keeps_library_and_reference_shape_on_save()
    {
        using TestEnvironment environment = TestEnvironment.Create();
        Write(Path.Combine(environment.Root, "library.node.json"), LibraryNodes);
        Write(Path.Combine(environment.Root, "flows.flow.json"), LibraryFlows);

        FlowImport nodeImport = environment.Flows.Import("library.node.json").ThrowIfError();
        Assert.Equal(["执行", "交付"], nodeImport.Nodes);
        Assert.Contains(nodeImport.Notes, note => note.Contains("新增节点"));

        FlowImport flowImport = environment.Flows.Import("flows.flow.json").ThrowIfError();
        Assert.Single(flowImport.Flows);

        KuroePaths paths = KuroePaths.At(environment.Root);
        string nodesText = File.ReadAllText(Path.Combine(paths.ConfigDirectory, "library.node.json"));
        Assert.Contains("\"Nodes\"", nodesText);

        string flowsText = File.ReadAllText(Path.Combine(paths.ConfigDirectory, "flows.flow.json"));
        Assert.Multiple(
            () => Assert.Contains("\"Flows\"", flowsText),
            () => Assert.Contains("\"Use\"", flowsText),
            () => Assert.Contains("\"Bindings\"", flowsText),
            () => Assert.Contains("\"Inputs\"", flowsText),
            () => Assert.DoesNotContain("\"Models\"", flowsText),
            () => Assert.DoesNotContain("\"ModelSlots\"", flowsText));

        using JsonDocument savedNodes = JsonDocument.Parse(nodesText);
        Assert.False(savedNodes.RootElement.TryGetProperty("Flows", out _));
        JsonElement libraryContainer = savedNodes.RootElement.GetProperty("Nodes")
            .EnumerateArray()
            .Single(node => node.GetProperty("Name").GetString() == "交付");
        JsonElement modelInput = libraryContainer.GetProperty("Inputs")
            .EnumerateArray()
            .Single(input => input.GetProperty("Name").GetString() == "MODEL_NAME");
        Assert.False(modelInput.TryGetProperty("Role", out _));
        Assert.True(
            libraryContainer.TryGetProperty("Forwarding", out JsonElement forwarding),
            nodesText);
        Assert.Equal("Constant", forwarding.GetProperty("MODEL_NAME").GetString());

        using JsonDocument savedFlows = JsonDocument.Parse(flowsText);
        Assert.False(savedFlows.RootElement.TryGetProperty("Nodes", out _));
        JsonElement reference = savedFlows.RootElement.GetProperty("Flows")[0].GetProperty("Root")
            .GetProperty("Nodes")[1];
        Assert.Equal("@MODEL_NAME", reference.GetProperty("Bindings").GetProperty("MODEL_NAME").GetString());
    }

    [Fact(DisplayName = "导入拒绝引用文件外库节点的流程")]
    public void Import_rejects_flow_referencing_library_node_outside_the_file()
    {
        using TestEnvironment environment = TestEnvironment.Create(LibraryNodes);
        Write(Path.Combine(environment.Root, "reuse.flow.json"), LibraryReferenceOnlyFlow);

        ErrorOr<FlowImport> imported = environment.Flows.Import("reuse.flow.json");

        Assert.Equal(
            ["流程 复用 的节点 干活：引用的节点 外部库 不在节点库。"],
            imported.ErrorsOrEmptyList.Select(error => error.Description));
    }

    private const string SingleFunnelFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
                  { "Name": "制定计划", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Parameters": { "Prompt": "写出计划。" }, "Outputs": [{ "Name": "计划", "Type": "Text" }], "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] },
                  { "Name": "分配执行", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "计划" }], "From": [ { "计划": "制定计划@计划" } ] }
                ]
              }
            }
          ]
        }
        """;

    private const string TwoCustomFlows = """
        {
          "Flows": [
            {
              "Name": "两级",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
                  { "Name": "制定计划", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "计划", "Type": "Text" }], "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] },
                  { "Name": "分配执行", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "计划" }], "From": [ { "计划": "制定计划@计划" } ] }
                ]
              }
            }
          ]
        }
        """;

    private const string LoopWithInputNode = """
        { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
          { "Name": "收话", "Kind": "Input", "Inputs": [{ "Name": "目标", "Type": "Text" }, { "Name": "回复", "Type": "Signal", "Optional": true }], "Outputs": [{ "Name": "回答", "Type": "Text" }], "From": [ { "目标": "@目标", "回复": "回话@回复" } ] },
          { "Name": "回话", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "回复", "Type": "Signal" }], "Inputs": [{ "Name": "回答" }], "From": [ { "回答": "收话@回答" } ] }
        ] } } ] }
        """;

    /// <summary>流程名两侧带空白，加载时去掉。</summary>
    private const string SurroundingSpacesFlowName = """
        { "Flows": [ { "Name": "  默认 ", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
          { "Name": "分析", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] }
        ] } } ] }
        """;
    private const string ExtraFlow = """
        { "Flows": [
          { "Name": "额外", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
            { "Name": "干活", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] }
          ] } }
        ] }
        """;

    /// <summary>一条与测试自带流程同名的流程，可独立装配。</summary>
    private const string OverwritingFlow = """
        { "Flows": [
          { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
            { "Name": "干活", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] }
          ] } }
        ] }
        """;

    private const string DuplicateImportedFlows = """
        { "Flows": [
          { "Name": "重复", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] } },
          { "Name": "重复", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] } }
        ] }
        """;

    /// <summary>只写流程，引用的节点库定义不在当前节点库，导入报缺定义。</summary>
    private const string LibraryReferenceOnlyFlow = """
        { "Flows": [
          { "Name": "复用", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
            { "Label": "干活", "Use": "外部库", "Bindings": { "MODEL_NAME": "@MODEL_NAME" } }
          ] } }
        ] }
        """;

    private const string LibraryNodes = """
        {
          "Nodes": [
            { "Name": "执行", "Kind": "Llm" },
            {
              "Name": "交付",
              "Kind": "Container",
              "Inputs": [{ "Name": "计划" }, { "Name": "MODEL_NAME", "Type": "Text" }],
              "Forwarding": { "计划": "Signal", "MODEL_NAME": "Constant" },
              "Nodes": [
                { "Label": "实施", "Use": "执行", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "计划": "@计划" } ] }
              ]
            }
          ]
        }
        """;

    private const string LibraryFlows = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
              { "Name": "制定计划", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "计划", "Type": "Text" }], "From": [ { "目标": "@目标" } ] },
              { "Label": "交付", "Use": "交付", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "计划": "制定计划@计划" } ] }
                ]
              }
            }
          ]
        }
        """;

    private static void Write(string path, string text) =>
        File.WriteAllText(path, FlowTestDefaults.EnsureFromInputsJson(LlmTestDefaults.ApplyJson(text)));
}
