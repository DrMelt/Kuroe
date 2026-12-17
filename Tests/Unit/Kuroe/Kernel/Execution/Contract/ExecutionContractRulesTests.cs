using Xunit;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Output;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.TestSupport;

namespace Kuroe.Kernel.Execution.Contract.Tests;

/// <summary>执行契约的端口级校验。</summary>
public sealed class ExecutionContractRulesTests
{
    private static readonly ExecutionPortName Required = new("required");

    [Fact(DisplayName = "校验接受已声明的必填输出")]
    public void ValidateAcceptsDeclaredRequiredOutput()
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
    public void ValidateRejectsUnknownOutput()
    {
        ExecutionRequest request = Request(new ExecutionOutputPort(Required, ExecutionPortKind.Text, true, false));
        ExecutionContract contract = new(
            new Dictionary<ExecutionPortName, ExecutionOutputValue>
            {
                [new ExecutionPortName("unknown")] = new(new ExecutionPortName("unknown"), "done"),
            });

        ExecutionContractRules.Validate(request, contract).AssertErrorCode(ExecutionErrorCodes.Contract);
    }

    [Fact(DisplayName = "校验只管端口归属，齐备由执行输出完整性判定")]
    public void ValidateChecksPortOwnershipNotCompleteness()
    {
        ExecutionRequest request = Request(new ExecutionOutputPort(Required, ExecutionPortKind.Text, true, false));

        Assert.False(ExecutionContractRules.Validate(request, ExecutionContract.Empty).IsError);
        ExecutionOutputRules.EnsureComplete(request, ExecutionOutputCache.Empty)
            .AssertErrorCode(ExecutionErrorCodes.OutputIncomplete);
    }

    [Fact(DisplayName = "无法完成的失败原因带错误码与统一文本")]
    public void ACannotCompleteFailureUsesOneText()
    {
        ExecutionFailure failure = ExecutionContractRules.CannotCompleteFailure(new CannotCompleteReport("缺少资料"));

        Assert.Equal(ExecutionErrorCodes.CannotComplete, failure.Code);
        Assert.Equal("模型报告无法完成：缺少资料", failure.Message);
    }

    [Fact(DisplayName = "合并输出接受已声明端口")]
    public void MergeOutputsAcceptsADeclaredPort()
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
    public void MergeOutputsAcceptsAPartialSubmission()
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
    public void MergeOutputsKeepsPortsNotSubmitted()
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

    [Fact(DisplayName = "合并输出拒绝不再声明的端口")]
    public void MergeOutputsRejectsPortsNoLongerDeclared()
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

        merged.AssertErrorCode(ExecutionErrorCodes.Contract);
    }

    [Fact(DisplayName = "合并输出拒绝普通端口上的静默位")]
    public void MergeOutputsRejectsASilentBitOnAPlainPort()
    {
        ExecutionRequest request = Request(new ExecutionOutputPort(Required, ExecutionPortKind.Text, true, false));

        Assert.True(ExecutionContractRules.MergeOutputs(
            request,
            null,
            [new ExecutionOutputValue(Required, "done", false)]).IsError);
    }

    [Fact(DisplayName = "合并输出拒绝未声明端口")]
    public void MergeOutputsRejectsAnUndeclaredPort()
    {
        ExecutionRequest request = Request(new ExecutionOutputPort(Required, ExecutionPortKind.Text, true, false));

        Assert.True(ExecutionContractRules.MergeOutputs(
            request,
            null,
            [new ExecutionOutputValue(new ExecutionPortName("other"), "done")]).IsError);
    }

    [Fact(DisplayName = "合并输出拒绝重复端口")]
    public void MergeOutputsRejectsDuplicatePorts()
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
            new ExecutorIdentity("test.executor"),
            [],
            [],
            outputs);
}
