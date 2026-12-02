using Xunit;
using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Request;

namespace Kuroe.Kernel.Execution.Shared.Tests;

/// <summary>执行契约的端口级校验。</summary>
public sealed class ExecutionContractRulesTests
{
    private static readonly ExecutionPortName Required = new("required");

    [Fact(DisplayName = "校验接受已声明的必填输出")]
    public void Validate_accepts_declared_required_output()
    {
        ExecutionRequest request = Request(new ExecutionOutputPort(Required, ExecutionPortKind.Text, true, false));
        ExecutionContract contract = new(
            new Dictionary<ExecutionPortName, ExecutionOutputValue>
            {
                [Required] = new(Required, "done"),
            });

        Assert.False(ExecutionContractRules.Validate(request, contract).IsError);
    }

    [Fact(DisplayName = "校验拒绝未知输出")]
    public void Validate_rejects_unknown_output()
    {
        ExecutionRequest request = Request(new ExecutionOutputPort(Required, ExecutionPortKind.Text, true, false));
        ExecutionContract contract = new(
            new Dictionary<ExecutionPortName, ExecutionOutputValue>
            {
                [new ExecutionPortName("unknown")] = new(new ExecutionPortName("unknown"), "done"),
            });

        Assert.True(ExecutionContractRules.Validate(request, contract).IsError);
    }

    [Fact(DisplayName = "校验拒绝缺少必填输出")]
    public void Validate_rejects_missing_required_output()
    {
        ExecutionRequest request = Request(new ExecutionOutputPort(Required, ExecutionPortKind.Text, true, false));

        Assert.True(ExecutionContractRules.Validate(request, ExecutionContract.Empty).IsError);
    }

    [Fact(DisplayName = "校验接受缺少必填输出时的无法完成")]
    public void Validate_accepts_cannot_complete_without_required_output()
    {
        ExecutionRequest request = Request(new ExecutionOutputPort(Required, ExecutionPortKind.Text, true, false));
        ExecutionContract contract = new(CannotCompleteReason: "无法完成");

        Assert.False(ExecutionContractRules.Validate(request, contract).IsError);
    }

    [Fact(DisplayName = "校验拒绝空白的无法完成原因")]
    public void Validate_rejects_blank_cannot_complete_reason()
    {
        ExecutionRequest request = Request(new ExecutionOutputPort(Required, ExecutionPortKind.Text, true, false));
        ExecutionContract contract = new(CannotCompleteReason: "   ");

        Assert.True(ExecutionContractRules.Validate(request, contract).IsError);
    }

    [Fact(DisplayName = "合并输出接受已声明端口")]
    public void MergeOutputs_accepts_a_declared_port()
    {
        ExecutionRequest request = Request(new ExecutionOutputPort(Required, ExecutionPortKind.Text, true, false));

        var merged = ExecutionContractRules.MergeOutputs(
            request,
            null,
            [new ExecutionOutputValue(Required, "done")]);

        Assert.False(merged.IsError);
        Assert.Equal("done", merged.Value[Required].Text);
    }

    [Fact(DisplayName = "合并输出接受部分端口")]
    public void MergeOutputs_accepts_a_partial_submission()
    {
        ExecutionPortName reason = new("reason");
        ExecutionRequest request = Request(
            new ExecutionOutputPort(Required, ExecutionPortKind.Text, true, false),
            new ExecutionOutputPort(reason, ExecutionPortKind.Text, true, false));

        var merged = ExecutionContractRules.MergeOutputs(
            request,
            null,
            [new ExecutionOutputValue(Required, "done")]);

        Assert.False(merged.IsError);
        Assert.Single(merged.Value);
        Assert.True(merged.Value.ContainsKey(Required));
    }

    [Fact(DisplayName = "合并输出保留未提交的端口")]
    public void MergeOutputs_keeps_ports_not_submitted()
    {
        ExecutionPortName reason = new("reason");
        ExecutionRequest request = Request(
            new ExecutionOutputPort(Required, ExecutionPortKind.Text, true, false),
            new ExecutionOutputPort(reason, ExecutionPortKind.Text, true, false));
        Dictionary<ExecutionPortName, ExecutionOutputValue> existing = new()
        {
            [Required] = new(Required, "旧值"),
            [reason] = new(reason, "理由"),
        };

        var merged = ExecutionContractRules.MergeOutputs(
            request,
            existing,
            [new ExecutionOutputValue(Required, "新值")]);

        Assert.False(merged.IsError);
        Assert.Equal("新值", merged.Value[Required].Text);
        Assert.Equal("理由", merged.Value[reason].Text);
    }

    [Fact(DisplayName = "合并输出丢弃不再声明的端口")]
    public void MergeOutputs_drops_ports_no_longer_declared()
    {
        ExecutionPortName removed = new("removed");
        ExecutionRequest request = Request(new ExecutionOutputPort(Required, ExecutionPortKind.Text, true, false));
        Dictionary<ExecutionPortName, ExecutionOutputValue> existing = new()
        {
            [Required] = new(Required, "旧值"),
            [removed] = new(removed, "旧值"),
        };

        var merged = ExecutionContractRules.MergeOutputs(
            request,
            existing,
            [new ExecutionOutputValue(Required, "新值")]);

        Assert.False(merged.IsError);
        Assert.Single(merged.Value);
        Assert.Equal("新值", merged.Value[Required].Text);
    }

    [Fact(DisplayName = "合并输出拒绝普通端口上的静默位")]
    public void MergeOutputs_rejects_a_silent_bit_on_a_plain_port()
    {
        ExecutionRequest request = Request(new ExecutionOutputPort(Required, ExecutionPortKind.Text, true, false));

        Assert.True(ExecutionContractRules.MergeOutputs(
            request,
            null,
            [new ExecutionOutputValue(Required, "done", false)]).IsError);
    }

    [Fact(DisplayName = "合并输出拒绝未声明端口")]
    public void MergeOutputs_rejects_an_undeclared_port()
    {
        ExecutionRequest request = Request(new ExecutionOutputPort(Required, ExecutionPortKind.Text, true, false));

        Assert.True(ExecutionContractRules.MergeOutputs(
            request,
            null,
            [new ExecutionOutputValue(new ExecutionPortName("other"), "done")]).IsError);
    }

    [Fact(DisplayName = "合并输出拒绝重复端口")]
    public void MergeOutputs_rejects_duplicate_ports()
    {
        ExecutionRequest request = Request(new ExecutionOutputPort(Required, ExecutionPortKind.Text, true, false));

        Assert.True(ExecutionContractRules.MergeOutputs(
            request,
            null,
            [
                new ExecutionOutputValue(Required, "done"),
                new ExecutionOutputValue(Required, "again"),
            ]).IsError);
    }

    private static ExecutionRequest Request(params ExecutionOutputPort[] outputs) =>
        new(
            new ExecutionOwnerId("task"),
            new ExecutionStepId("step"),
            [],
            [],
            outputs);
}
