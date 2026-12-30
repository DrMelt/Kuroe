using ErrorOr;
using Kuroe.Application.Model;
using Xunit;

using Kuroe.EventGateway.Errors;
using Kuroe.EventGateway.Processing;
namespace Kuroe.EventGateway.Tests;

/// <summary>事件入口客户端：经客户端会话读取流程列表、选择实现并提交任务。</summary>
public sealed class GatewayClientTests
{
    [Fact(DisplayName = "读取流程列表返回会话中的全部模板")]
    public async Task FlowsAreReadFromSession()
    {
        StubClientSession session = new([Flow("审查", "graph"), Flow("审查", "maf")]);
        GatewayClient client = new(session);

        ErrorOr<IReadOnlyList<FlowTemplateView>> flows = await client.FlowsAsync(TestContext.Current.CancellationToken);

        Assert.False(flows.IsError);
        Assert.Equal(2, flows.Value.Count);
        Assert.Equal("审查", flows.Value[0].Name);
        Assert.Equal("maf", flows.Value[1].Implementation.Value);
    }

    [Fact(DisplayName = "按流程名与实现选择唯一匹配模板")]
    public async Task ResolveFlowSelectsByImplement()
    {
        StubClientSession session = new([Flow("审查", "graph"), Flow("审查", "maf")]);
        GatewayClient client = new(session);

        ErrorOr<FlowTemplateView> flow = await client.ResolveFlowAsync(
            "审查",
            "maf",
            "审查规则",
            TestContext.Current.CancellationToken);

        Assert.False(flow.IsError);
        Assert.Equal("maf", flow.Value.Implementation.Value);
    }

    [Fact(DisplayName = "未指定实现且存在多个实现时要求规则指定实现")]
    public async Task ResolveFlowRejectsAmbiguousImplementation()
    {
        StubClientSession session = new([Flow("审查", "graph"), Flow("审查", "maf")]);
        GatewayClient client = new(session);

        ErrorOr<FlowTemplateView> flow = await client.ResolveFlowAsync(
            "审查",
            null,
            "审查规则",
            TestContext.Current.CancellationToken);

        Assert.True(flow.IsError);
        Assert.Equal(GatewayErrorCodes.ConfigInvalid, flow.ErrorsOrEmptyList[0].Code);
    }

    [Fact(DisplayName = "流程不存在时返回流程未找到")]
    public async Task ResolveFlowReportsMissingFlow()
    {
        StubClientSession session = new([Flow("审查", "graph")]);
        GatewayClient client = new(session);

        ErrorOr<FlowTemplateView> flow = await client.ResolveFlowAsync(
            "构建",
            null,
            "构建规则",
            TestContext.Current.CancellationToken);

        Assert.True(flow.IsError);
        Assert.Equal(GatewayErrorCodes.FlowNotFound, flow.ErrorsOrEmptyList[0].Code);
    }

    [Fact(DisplayName = "提交任务按开始输入转换并取回任务号")]
    public async Task SubmitConvertsInputsAndReturnsTaskId()
    {
        StubClientSession session = new([Flow("审查", "graph")]);
        GatewayClient client = new(session);

        ErrorOr<string> submitted = await client.SubmitAsync(
            Flow("审查", "graph"),
            new Dictionary<string, string> { ["仓库"] = "DrMelt/Kuroe", ["PR"] = "42" },
            TestContext.Current.CancellationToken);

        Assert.Equal("0123456789abcdef0123456789abcdef", submitted.Value);
        (FlowTemplateView selected, StartInputs inputs) = Assert.Single(session.Submitted);
        Assert.Equal("审查", selected.Name);
        Assert.Equal("DrMelt/Kuroe", inputs.Text(new PortName("仓库")));
        Assert.Equal("42", inputs.Text(new PortName("PR")));
    }

    [Fact(DisplayName = "会话错误原样返回")]
    public async Task SessionFailureIsReturned()
    {
        StubClientSession session = new([Flow("审查", "graph")])
        {
            Submit = (_, _) => [Error.Failure(FlowErrorCodes.FlowAssembly, "提交失败。")],
        };
        GatewayClient client = new(session);

        ErrorOr<string> submitted = await client.SubmitAsync(
            Flow("审查", "graph"),
            new Dictionary<string, string>(),
            TestContext.Current.CancellationToken);

        Assert.True(submitted.IsError);
        Assert.Equal(FlowErrorCodes.FlowAssembly, submitted.ErrorsOrEmptyList[0].Code);
    }

    private static FlowTemplateView Flow(string name, string implementation) =>
        new(name, null, [], [], [], new FlowImplementation(implementation));
}
