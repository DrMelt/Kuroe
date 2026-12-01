using Kuroe.Flow.Persistence.Serialization.Graph;
using Kuroe.Flow.Records.Shared;
using System.Text.Json;
using System.Text.Json.Nodes;
using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.Flow.Graph.Shared.Graph.Records;
using Kuroe.Flow.Graph.Shared.RuntimeGraph.Nodes;
using Kuroe.Flow.Graph.Shared.StaticGraph;
using Kuroe.Kernel.Tasks.Runtime;
using Kuroe.Kernel.Tasks.Runtime.Persistence;
using Kuroe.Kernel.Tasks.Records.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Integration.Tests.Runtime.Engine;

/// <summary>单节点最高执行次数：路径达上限后不再启动新执行，未成功的停在阻塞且重新执行不放行。</summary>
public sealed class ExecutionLimitTests
{
    [Theory]
    [InlineData("failed", Label = "执行失败")]
    [InlineData("uncollected", Label = "输出未收口")]
    public void Exhausted_limit_blocks_and_rejects_rerun(string reason)
    {
        string flow = reason == "uncollected" ? SingleNodeLimitFlow : FailingNodeFlow;

        using TestEnvironment environment = TestEnvironment.Create(flow);
        switch (reason)
        {
            case "failed":
                environment.Runner.FailsWhen = _ => true;
                break;
            case "uncollected":
                environment.Runner.SubmitsPorts = false;
                break;
        }

        TaskId id = environment.Submit("补齐 README");
        environment.Settle(id);
        environment.Tasks.Rerun(id).ThrowIfError();
        TaskSnapshot blocked = environment.Settle(id);

        WorkTask task = environment.Registry.Find(id).ThrowIfError();
        Assert.Equal(TaskState.Blocked, blocked.State);
        Assert.Equal(2, Executions(task, "干活"));
        Assert.True(environment.Tasks.Rerun(id).IsError, "达到上限的节点不能再重新执行");

        if (reason == "failed")
        {
            Assert.Contains(blocked.Journal,
                entry => entry.Level == JournalLevel.Error && entry.Text.Contains("已达上限"));
        }
    }

    [Fact(DisplayName = "容器上限是发布次数，不限制成员执行次数")]
    public void Container_limit_does_not_cap_member_retries()
    {
        using TestEnvironment environment = TestEnvironment.Create(SingleExecutionContainerFlow);
        environment.Runner.FailsWhen = _ => true;

        TaskId id = environment.Submit("补齐 README");
        TaskSnapshot blocked = environment.Settle(id);

        WorkTask task = environment.Registry.Find(id).ThrowIfError();
        Assert.Equal(TaskState.Blocked, blocked.State);
        Assert.Equal(1, Executions(task, "干活"));
        Assert.False(environment.Tasks.Rerun(id).IsError);
    }

    [Fact(DisplayName = "引用容器时覆盖库定义上限，未覆盖时继承库定义。上限属于容器自身，不传给成员")]
    public void Reference_overrides_and_inherits_container_limit()
    {
        using TestEnvironment environment = TestEnvironment.Create(ReferenceContainerLimitFlow);
        TaskId id = environment.Submit("补齐 README");
        environment.Settle(id);

        NodeGraph graph = environment.FlowCatalog.FindCompiled(new FlowName("默认")).ThrowIfError().Graph;
        Assert.Equal(5, graph.Containers
            .Single(node => node.Path.Value == "整体/较重").MaxExecutions);
        Assert.Equal(3, graph.Containers
            .Single(node => node.Path.Value == "整体/较轻").MaxExecutions);
        Assert.Equal(ExecutableSpec.DefaultMaxExecutions, graph.ExecutableNodes
            .Single(node => node.Path.Value == "整体/较重/干活").MaxExecutions);
    }

    [Fact(DisplayName = "引用库执行定义时覆盖库上限，未覆盖时继承库定义")]
    public void Reference_overrides_and_inherits_library_limit()
    {
        using TestEnvironment environment = TestEnvironment.Create(LibraryLimitFlow);
        TaskId id = environment.Submit("补齐 README");
        environment.Settle(id);

        NodeGraph graph = environment.FlowCatalog.FindCompiled(new FlowName("默认")).ThrowIfError().Graph;
        Assert.Equal(5, graph.ExecutableNodes
            .Single(node => node.Label.Value == "覆盖干活").MaxExecutions);
        Assert.Equal(3, graph.ExecutableNodes
            .Single(node => node.Label.Value == "继承干活").MaxExecutions);
    }

    [Fact(DisplayName = "容器每次外部触发建立新实例，成员执行上限分别计数")]
    public void Container_trigger_creates_new_instance_with_separate_limit()
    {
        using TestEnvironment environment = TestEnvironment.Create(ContainerRoundFlow);

        TaskId id = environment.Submit("补齐 README");
        TaskSnapshot done = environment.Settle(id);

        WorkTask task = environment.Registry.Find(id).ThrowIfError();
        Assert.Equal(TaskState.Done, done.State);
        Assert.Equal(2, Executions(task, "轮次"));
        Assert.Equal(2, Executions(task, "执行"));
    }

    [Fact(DisplayName = "容器实例记录随存档保留")]
    public void Container_instances_are_captured()
    {
        using TestEnvironment environment = TestEnvironment.Create(ContainerRoundFlow, persistTasks: true);

        TaskId id = environment.Submit("补齐 README");
        environment.Settle(id);

        WorkTask task = environment.Registry.Find(id).ThrowIfError();
        TaskRecord record = new TaskRecordCapture(task).CaptureRecord().ThrowIfError();
        GraphFlowStateRecord state = Assert.IsType<GraphFlowStateRecord>(record.Flow.State);
        ContainerNodeRecord container = state.Nodes
            .OfType<ContainerNodeRecord>()
            .Single(node => node.Path.Value == "整体/组");

        Assert.Equal(2, container.Instances?.Count);
        IReadOnlyList<ContainerInstanceRecord> instances = container.Instances
            ?? throw new InvalidOperationException("容器实例缺失。");
        Assert.Equal("fake", instances[0].InputTexts[new PortName("MODEL_NAME")]);
        Assert.Equal("fake", instances[1].InputTexts[new PortName("MODEL_NAME")]);
        Assert.Equal("root/整体/组#1", instances[0].Id.Text);
        Assert.Equal("root/整体/组#2", instances[1].Id.Text);
        Assert.Equal(InstanceId.Root, instances[0].Id.Parent);
        Assert.Equal("整体/组", instances[0].Id.ContainerPath?.Value);
        Assert.Equal(1, instances[0].Id.Sequence);
        Assert.Contains(container.Instances[0].Nodes, node => node.Path.Value == "整体/组/执行" && node.Ports is { Count: > 0 });
        Assert.Contains(container.Instances[1].Nodes, node => node.Path.Value == "整体/组/执行" && node.Ports is { Count: > 0 });
        Assert.Contains(state.ExecutionInstances, instance => instance.Instance.Text == "root/整体/组#1");
        Assert.Contains(state.ExecutionInstances, instance => instance.Instance.Text == "root/整体/组#2");

        GraphFlowRecordCodec codec = new();
        FlowRecordData data = codec.Write(record.Flow.Definition, state).ThrowIfError();
        JsonObject archived = JsonNode.Parse(data.State.GetRawText())!.AsObject();
        JsonObject archivedContainer = archived["Nodes"]!.AsArray()
            .Select(node => node!.AsObject())
            .Single(node =>
            {
                JsonArray levels = node["Path"]!["Levels"]!.AsArray();
                return levels[levels.Count - 1]!.GetValue<string>() == "组";
            });
        JsonObject archivedInstance = archivedContainer["Instances"]!.AsArray()[0]!["Id"]!.AsObject();
        Assert.Equal(InstanceId.Root.Sequence, archivedInstance["Parent"]!["Sequence"]!.GetValue<int>());
        Assert.Equal(
            "整体/组",
            string.Join('/', archivedInstance["ContainerPath"]!["Levels"]!.AsArray().Select(level => level!.GetValue<string>())));
        Assert.Equal(1, archivedInstance["Sequence"]!.GetValue<int>());

        GraphFlowStateRecord read = Assert.IsType<GraphFlowStateRecord>(codec.ReadState(data).ThrowIfError());
        ContainerNodeRecord roundTrip = read.Nodes
            .OfType<ContainerNodeRecord>()
            .Single(node => node.Path.Value == "整体/组");
        Assert.Equal(2, roundTrip.Instances?.Count);
        IReadOnlyList<ContainerInstanceRecord> roundTripInstances = roundTrip.Instances
            ?? throw new InvalidOperationException("容器实例缺失。");
        Assert.Equal("fake", roundTripInstances[0].InputTexts[new PortName("MODEL_NAME")]);
        Assert.Equal("root/整体/组#1", roundTripInstances[0].Id.Text);
        Assert.Equal("整体/组", roundTripInstances[0].Id.ContainerPath?.Value);
        Assert.Equal(1, roundTripInstances[0].Id.Sequence);
        Assert.Contains(read.ExecutionInstances, instance => instance.Instance.Text == "root/整体/组#1");
        Assert.Contains(read.ExecutionInstances, instance => instance.Instance.Text == "root/整体/组#2");

        JsonObject incomplete = JsonNode.Parse(data.State.GetRawText())!.AsObject();
        incomplete.Remove("ExecutionInstances");
        FlowRecordData missing = data with { State = JsonSerializer.SerializeToElement(incomplete) };
        Assert.True(codec.ReadState(missing).IsError);

        JsonObject malformed = JsonNode.Parse(data.State.GetRawText())!.AsObject();
        JsonObject malformedExecution = malformed["ExecutionInstances"]!.AsArray()[0]!.AsObject();
        malformedExecution["Instance"]!.AsObject().Remove("Sequence");
        FlowRecordData invalid = data with { State = JsonSerializer.SerializeToElement(malformed) };
        Assert.True(codec.ReadState(invalid).IsError);
    }

    /// <summary>恒失败的单个节点，满 2 次后停在阻塞。</summary>
    private const string FailingNodeFlow = """
        {
          "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
            { "Name": "干活", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "MaxExecutions": 2, "From": [ { "目标": "@目标" } ] }
          ] } } ]
        }
        """;

    /// <summary>容器每轮由外部 Trigger 启动，成员上限按实例分别计数。</summary>
    private const string ContainerRoundFlow = """
        {
          "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
            { "Name": "轮次", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "MaxExecutions": 2, "Inputs": [{ "Name": "循环" }], "Outputs": [{ "Name": "触发", "Type": "Signal" }], "From": [ { "循环": "@目标" }, { "循环": "组@完成" } ] },
            { "Name": "组", "Kind": "Container", "Inputs": [{ "Name": "启动", "Type": "Signal", "Mode": "Trigger" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "启动": "轮次@触发" } ], "Outputs": [{ "Name": "完成", "Type": "Text", "Ref": "执行@完成" }], "Nodes": [
              { "Name": "执行", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "MaxExecutions": 1, "Inputs": [{ "Name": "触发", "Type": "Signal" }], "Outputs": [{ "Name": "完成", "Type": "Text" }], "From": [ { "触发": "@启动" } ] }
            ] }
          ] } } ]
        }
        """;

    /// <summary>声明输出端口却不交回的单个节点，限两次执行。</summary>
    private const string SingleNodeLimitFlow = """
        {
          "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
            { "Name": "干活", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "MaxExecutions": 2, "Outputs": [{ "Name": "结论", "Type": "Text" }], "From": [ { "目标": "@目标" } ] }
          ] } } ]
        }
        """;

    /// <summary>容器发布上限 1 次，不限制成员执行次数，成员失败后停驻。</summary>
    private const string SingleExecutionContainerFlow = """
        {
          "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "MaxExecutions": 1, "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
            { "Name": "干活", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ] }
          ] } } ]
        }
        """;

    /// <summary>库容器定义声明发布次数上限，引用处可覆盖或继承。</summary>
    private const string ReferenceContainerLimitFlow = """
        {
          "Nodes": [
            { "Name": "干活组", "Kind": "Container", "MaxExecutions": 3, "Inputs": [{ "Name": "入口" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant" }], "Nodes": [
              { "Name": "干活", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "入口": "@入口" } ] }
            ] }
          ],
          "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
            { "Label": "较重", "Use": "干活组", "MaxExecutions": 5, "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "入口": "@目标" } ] },
            { "Label": "较轻", "Use": "干活组", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "入口": "@目标" } ] }
          ] } } ]
        }
        """;

    /// <summary>库执行定义声明上限，引用处可覆盖或继承。</summary>
    private const string LibraryLimitFlow = """
        {
          "Nodes": [
            { "Name": "干活库", "Kind": "Llm", "Parameters": { "Tools": [] }, "MaxExecutions": 3 }
          ],
          "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
            { "Label": "覆盖干活", "Use": "干活库", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "MaxExecutions": 5, "From": [ { "目标": "@目标" } ] },
            { "Label": "继承干活", "Use": "干活库", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ] }
          ] } } ]
        }
        """;

    /// <summary>执行节点按启动的执行记录计数。</summary>
    private static int Executions(WorkTask task, string label) =>
        task.Snapshot().View.Steps
            .Single(step => step.Label == label)
            .Executions.Count;
}
