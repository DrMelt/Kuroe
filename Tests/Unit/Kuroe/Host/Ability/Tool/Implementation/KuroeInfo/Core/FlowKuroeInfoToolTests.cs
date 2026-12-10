using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Kernel.Control.Shared;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo.Tests;

/// <summary>流程查询工具：列出流程名与查看指定流程。宿主输入名取自宿主开始输入表。</summary>
public sealed class FlowKuroeInfoToolTests
{
    private static readonly FlowTemplateView Flow = new(
        "默认",
        "示例",
        [
            new FlowStartPortView(
                "启动路径",
                "Text",
                null,
                null,
                null,
                FlowStartKind.Host,
                "WORKSPACE_PATH")
            {
                Constant = true,
            },
        ],
        [],
        [],
        new FlowImplementation("graph"),
        FlowPageShapes.Block,
        [])
    {
        Engine = "图流程",
    };

    [Fact(DisplayName = "流程清单渲染流程名与说明")]
    public void ListFlows_renders_the_flow_name_and_description()
    {
        FlowKuroeInfoTool tool = new(new FakeFlowCatalog());

        string output = Call(tool, "ListFlows");

        Assert.Contains("默认", output, StringComparison.Ordinal);
        Assert.Contains("示例", output, StringComparison.Ordinal);
        Assert.Contains("图流程", output, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "流程查询渲染展开后的流程")]
    public void GetFlow_renders_the_expanded_flow()
    {
        FlowKuroeInfoTool tool = new(new FakeFlowCatalog());

        JsonElement data = Data(tool, "GetFlow", ("flowName", "默认"));

        JsonElement flow = Assert.Single(data.GetProperty("flows").EnumerateArray());
        Assert.Equal("默认", flow.GetProperty("name").GetString());
        Assert.Equal("图流程", flow.GetProperty("engine").GetString());
        Assert.Equal("示例", flow.GetProperty("description").GetString());
        Assert.Contains(flow.GetProperty("startPorts").EnumerateArray(),
            port => port.GetString()!.Contains("WORKSPACE_PATH", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "流程查询从宿主开始输入表取名")]
    public void GetFlow_shows_the_host_start_input_from_the_form()
    {
        FlowKuroeInfoTool tool = new(new FakeFlowCatalog());

        string output = Call(tool, "GetFlow", ("flowName", "默认"));

        Assert.Contains("启动路径←WORKSPACE_PATH", output, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "流程查询拒绝缺少或空白名称")]
    public void GetFlow_rejects_a_missing_or_blank_name()
    {
        FlowKuroeInfoTool tool = new(new FakeFlowCatalog());

        Assert.Contains("缺少参数 flowName", Call(tool, "GetFlow"), StringComparison.Ordinal);
        Assert.Contains("缺少流程名", Call(tool, "GetFlow", ("flowName", "   ")), StringComparison.Ordinal);
    }

    private static string Call(FlowKuroeInfoTool tool, string name, params (string Name, object? Value)[] values) =>
        ToolResult.Render(tool.Functions.Single(function => function.Definition.Path.Name.Value == name)
            .Invoke(new ToolCallArguments(values.ToDictionary(value => value.Name, value => value.Value))));

    private static JsonElement Data(FlowKuroeInfoTool tool, string name, params (string Name, object? Value)[] values) =>
        tool.Functions.Single(function => function.Definition.Path.Name.Value == name)
            .Invoke(new ToolCallArguments(values.ToDictionary(value => value.Name, value => value.Value)))
            .Value.Data;

    private sealed class FakeFlowCatalog : IFlowTemplateCatalog
    {
        public IReadOnlyList<FlowTemplateView> All() => [Flow];

        public IReadOnlyList<FlowTemplateView> FindAll(FlowName name) =>
            name.Value == Flow.Name ? [Flow] : [];

        public ErrorOr<FlowTemplateView> Find(FlowName name, FlowImplementation implementation) =>
            name.Value == Flow.Name && Flow.Implementation == implementation
                ? Flow
                : Error.NotFound("Flow.NotFound", $"没有流程 {name}。");
    }
}
