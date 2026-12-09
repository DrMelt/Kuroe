using System.Text.Json;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.Rules;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Integration.Tests.Runtime.Engine;

/// <summary>节点的输出校验规则进入执行请求并在执行核判定：新建与恢复路径都带同一份规则，
/// 规则只引用可交回输出端口，规则失败与输出不完整各自给出可区分的原因。</summary>
public sealed class OutputRuleTests
{
    [Fact(DisplayName = "新建路径的执行请求携带节点声明的规则")]
    public void A_new_execution_request_carries_the_declared_rules()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.OutputRuleFlow);

        TaskId id = environment.Submit("目标");
        environment.Settle(id);

        ExecutionRule rule = Assert.Single(RulesOf(Ruled(environment)));
        Assert.Equal("成稿", rule.Name.Value);
        Assert.Equal("结论必须触发", rule.Message);
    }

    [Fact(DisplayName = "规则只引用可交回的输出端口")]
    public void Rules_reference_only_submittable_output_ports()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.OutputRuleFlow);

        TaskId id = environment.Submit("目标");
        environment.Settle(id);

        ExecutionRequest request = Ruled(environment);
        HashSet<string> ports = [.. request.OutputPorts.Select(port => port.Name.Value)];

        Assert.NotEmpty(ports);
        Assert.All(RulesOf(request).SelectMany(rule => Ports(rule.Expression)),
            port => Assert.Contains(port, ports));
    }

    [Fact(DisplayName = "恢复路径的执行请求携带同一份规则")]
    public async Task A_restored_execution_request_carries_the_same_rules()
    {
        string root = Path.Combine(Path.GetTempPath(), "kuroe-tests", Guid.NewGuid().ToString("N"));
        TestEnvironment first = TestEnvironment.Create(TestFlows.OutputRuleFlow, persistTasks: true, root: root);

        try
        {
            TaskId id = first.Submit("目标");
            await first.SettleAsync(id);
            IReadOnlyList<string> created = [.. RulesOf(Ruled(first)).Select(rule => rule.Name.Value)];
            await first.Tasks.ShutdownAsync();

            using TestEnvironment second = TestEnvironment.Create(
                TestFlows.OutputRuleFlow,
                seedCatalog: false,
                persistTasks: true,
                root: root);
            ExecutionRequest restored = second.Registry
                .Find(id)
                .ThrowIfError()
                .Executions
                .Select(execution => execution.Request)
                .Single(request => request.Rules is not null);
            ExecutionRule rule = Assert.Single(RulesOf(restored));

            Assert.Equal("成稿", rule.Name.Value);
            Assert.Equal("结论必须触发", rule.Message);
            Assert.Equal(created, RulesOf(restored).Select(rule => rule.Name.Value));
        }
        finally
        {
            first.Dispose();

            try
            {
                Directory.Delete(root, recursive: true);
            }
            catch (IOException)
            {
                // 第二个实例可能已经清理临时目录
            }
        }
    }

    [Fact(DisplayName = "规则不成立时收口失败并给出规则名与提示文本")]
    public void A_broken_rule_fails_the_settlement_with_the_rule_name()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.OutputRuleFlow);
        environment.Runner.PortValuesJson = """{ "结论": { "text": "结论产出", "trigger": false } }""";

        TaskId id = environment.Submit("目标");
        environment.Settle(id);

        IReadOnlyList<string> failures = Failures(environment, id);
        Assert.Contains(failures, failure => failure.Contains("成稿", StringComparison.Ordinal));
        Assert.Contains(failures, failure => failure.Contains("结论必须触发", StringComparison.Ordinal));
        Assert.DoesNotContain(failures, failure => failure.Contains("尚未产出", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "收口阶段按规则判定，交回阶段跳过的规则在齐备后生效")]
    public void Settlement_judges_the_rules_the_submission_stage_skipped()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.OutputRuleSettlementFlow);

        TaskId id = environment.Submit("目标");
        environment.Settle(id);

        Assert.Contains(
            Failures(environment, id),
            failure => failure.Contains("上下文不该触发", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "输出不完整时按缺失端口报错，不带规则失败原因")]
    public void An_incomplete_output_reports_the_missing_port_instead_of_the_rule()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.OutputRuleFlow);
        environment.Runner.SubmitsPorts = false;

        TaskId id = environment.Submit("目标");
        environment.Settle(id);

        IReadOnlyList<string> failures = Failures(environment, id);
        Assert.Contains(failures, failure => failure.Contains("尚未产出", StringComparison.Ordinal));
        Assert.Contains(failures, failure => failure.Contains("结论", StringComparison.Ordinal));
        Assert.DoesNotContain(failures, failure => failure.Contains("成稿", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "交回工具的端口 schema 写出规则对触发位的要求")]
    public void The_port_tool_schema_states_the_trigger_requirement()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.OutputRuleFlow);

        TaskId id = environment.Submit("目标");
        environment.Settle(id);

        ExecutionId ruled = environment.Runner.Started.First(execution => execution.Input.Rules is not null).Id;
        ToolFunction declared = Assert.Single(environment.PortToolFor(ruled).Functions);

        JsonElement port = SchemaOf(Assert.Single(declared.Definition.Parameters))
            .GetProperty("properties")
            .GetProperty("结论");
        Assert.Equal("要求触发", port.GetProperty("triggerRequirement").GetString());
    }

    /// <summary>带规则的这次执行的请求。规则随执行输入进入请求，图侧执行对象给出同一份请求。</summary>
    private static ExecutionRequest Ruled(TestEnvironment environment) =>
        environment.GraphExecution(
            environment.Runner.Started.First(execution => execution.Input.Rules is not null).Id)
            .Request;

    private static IReadOnlyList<ExecutionRule> RulesOf(ExecutionRequest request) =>
        request.Rules?.Rules ?? [];

    private static IEnumerable<string> Ports(ExecutionExpression expression) =>
        expression switch
        {
            ExecutionExpression.All all => all.Operands.SelectMany(Ports),
            ExecutionExpression.Any any => any.Operands.SelectMany(Ports),
            ExecutionExpression.Not not => Ports(not.Operand),
            ExecutionExpression.Port port => [port.Name.Value],
            ExecutionExpression.Count count => count.Operands.SelectMany(Ports),
            _ => [],
        };

    private static IReadOnlyList<string> Failures(TestEnvironment environment, TaskId id) =>
    [
        .. environment.Registry
            .Find(id)
            .ThrowIfError()
            .Executions
            .SelectMany(execution => execution.Snapshot().Failures),
    ];
    /// <summary>写出参数 schema 的属性对象。</summary>
    private static JsonElement SchemaOf(ToolParameter parameter)
    {
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            parameter.WriteSchema(writer);
        }

        using JsonDocument document = JsonDocument.Parse(buffer.ToArray());

        return document.RootElement.Clone();
    }
}