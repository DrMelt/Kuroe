using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Tasks.Records.Shared;
using Kuroe.Kernel.Tasks.Runtime;
using Kuroe.Kernel.Tasks.Runtime.Persistence;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;
using KernelExecutionSnapshot = Kuroe.Kernel.Execution.Shared.State.ExecutionSnapshot;

namespace Kuroe.Integration.Tests.Persistence;

/// <summary>存档只保存输出状态：最终产出不单独保存，恢复后由输出状态与执行请求的输出端口计算。</summary>
public sealed class TaskRecordOutputStateTests
{
    [Fact(DisplayName = "存档按段保留契约段与执行器段")]
    public void Capture_keeps_both_output_sections()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.ContextPortFlow, persistTasks: true);
        TaskId id = environment.Submit("保留两段");
        environment.Settle(id);
        WorkTask task = environment.Registry.Find(id).ThrowIfError();

        TaskRecord record = new TaskRecordCapture(task).CaptureRecord().ThrowIfError();

        Assert.Contains(record.Executions, execution => execution.Outputs?.ContractOutputs is not null);
        Assert.Contains(record.Executions, execution => execution.Outputs?.ExecutorOutputs is not null);
        Assert.DoesNotContain(
            record.Executions,
            execution => execution.Outputs is { ContractOutputs: null, ExecutorOutputs: null, CannotComplete: null });
    }

    [Fact(DisplayName = "存档保留成功执行的输出状态")]
    public void Capture_keeps_the_output_state_of_a_successful_execution()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow, persistTasks: true);
        TaskId id = environment.Submit("保留输出状态");
        environment.Settle(id);
        WorkTask task = environment.Registry.Find(id).ThrowIfError();

        TaskRecord record = new TaskRecordCapture(task).CaptureRecord().ThrowIfError();

        Assert.Contains(
            record.Executions,
            execution => execution.State == Kuroe.Kernel.Execution.Shared.State.ExecutionState.Succeeded
                && execution.Outputs?.ContractOutputs is not null);
    }

    [Fact(DisplayName = "恢复后的执行最终产出由输出状态与执行端口计算")]
    public async Task Restored_executions_assemble_their_output_from_the_stored_state()
    {
        string root = Path.Combine(Path.GetTempPath(), "kuroe-tests", Guid.NewGuid().ToString("N"));
        TestEnvironment first = TestEnvironment.Create(TestFlows.PortFlow, persistTasks: true, root: root);

        try
        {
            TaskId id = first.Submit("恢复输出状态");
            await first.SettleAsync(id);
            await first.Tasks.ShutdownAsync();

            using TestEnvironment second = TestEnvironment.Create(
                TestFlows.PortFlow,
                seedCatalog: false,
                persistTasks: true,
                root: root);
            WorkTask restored = second.Registry.Find(id).ThrowIfError();
            IReadOnlyList<KernelExecutionSnapshot> succeeded =
            [
                .. restored.Executions
                    .Select(execution => execution.Snapshot())
                    .Where(snapshot => snapshot.State == Kuroe.Kernel.Execution.Shared.State.ExecutionState.Succeeded),
            ];

            Assert.NotEmpty(succeeded);
            Assert.All(succeeded, snapshot =>
            {
                ExecutionOutput? output = snapshot.Output;
                Assert.NotNull(output);
                Assert.Equal(ExpectedPorts(snapshot), output.Values.Select(value => value.Port));
            });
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

    /// <summary>按执行请求的输出端口声明序取已产出端口，作为最终产出的期望顺序。</summary>
    private static IReadOnlyList<ExecutionPortName> ExpectedPorts(KernelExecutionSnapshot snapshot)
    {
        IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue> produced = snapshot.Outputs.Outputs.Produced;

        return [.. snapshot.Request.OutputPorts.Select(port => port.Name).Where(produced.ContainsKey)];
    }
}