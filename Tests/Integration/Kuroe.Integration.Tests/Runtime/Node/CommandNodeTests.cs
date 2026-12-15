using Kuroe.Kernel.TaskModel.Contract;
using Process;
using Xunit;

namespace Kuroe.Integration.Tests.Runtime.Node;

/// <summary>命令执行节点：按版本执行命令，输出与完成信号进入下游，启动失败阻塞并记录原因。
/// 命令走进程替身，文件与流程走真实实现。</summary>
public sealed class CommandNodeTests
{
    /// <summary>进程替身给出的版本输出。</summary>
    private const string Version = "1.2.3";

    [Fact(DisplayName = "命令输出与完成标记进入下游文件")]
    public void CommandOutputAndCompletionEnterTheDownstreamFiles()
    {
        using TestEnvironment environment = TestEnvironment.Create(CommandFlow, process: new ReplyProcess());

        TaskId id = environment.Submit("运行命令");
        TaskSnapshot done = environment.Settle(id);

        Assert.Equal(TaskState.Done, done.State);

        Assert.Equal(Version, File.ReadAllText(Path.Combine(environment.Root, "out", "version.txt")));
        Assert.Equal(Version, File.ReadAllText(Path.Combine(environment.Root, "out", "completed.txt")));
    }

    [Fact(DisplayName = "缺少程序时任务阻塞并记录原因")]
    public void MissingProgramBlocksTheTaskAndRecordsTheReason()
    {
        using TestEnvironment environment = TestEnvironment.Create(
            MissingProgramFlow,
            process: new UnstartableProcess());

        TaskId id = environment.Submit("运行缺失命令");
        TaskSnapshot blocked = environment.Wait(id, snapshot => snapshot.State == TaskState.Blocked);

        Assert.Contains(blocked.RecordEntries,
            entry => entry.Level == ProcessRecordLevel.Error && entry.Text.Contains("无法启动"));
        Assert.False(File.Exists(Path.Combine(environment.Root, "out", "completed.txt")), $"{Path.Combine(environment.Root, "out", "completed.txt")} 不应存在。");
    }

    /// <summary>进程替身：一律给出固定版本输出。</summary>
    private sealed class ReplyProcess : IProcessRunner
    {
        public ProcessResult Run(
            string program,
            IReadOnlyList<string> arguments,
            string workingDirectory,
            TimeSpan timeout) =>
            new(Version, 0, TimedOut: false);
    }

    /// <summary>进程替身：任何程序都无法启动。</summary>
    private sealed class UnstartableProcess : IProcessRunner
    {
        public ProcessResult Run(
            string program,
            IReadOnlyList<string> arguments,
            string workingDirectory,
            TimeSpan timeout) =>
            throw new ProcessStartException($"无法启动 {program}。");
    }

    /// <summary>命令节点执行 dotnet --version，输出经文件写入节点落到文件。</summary>
    private const string CommandFlow = """
        {
          "HostStartInputs": { "默认": { "基准": "WORKSPACE_PATH" } },
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "基准", "Type": "Text", "Mode": "Constant" }],
              
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "基准", "Type": "Text" }, { "Name": "目标" }], "From": [ { "目标": "@目标" } ], "Bindings": { "基准": "@基准" }, "Nodes": [
                  {
                    "Name": "版本",
                    "Kind": "Command",
                    "Parameters": { "Program": "dotnet", "Arguments": ["--version"] },
                    "Inputs": [{ "Name": "触发", "Type": "Signal", "Optional": true }],
                    "From": [{ "触发": "@目标" }]
                  },
                  {
                    "Name": "再次",
                    "Kind": "Command",
                    "Parameters": { "Program": "dotnet", "Arguments": ["--version"] },
                    "Inputs": [{ "Name": "触发", "Type": "Signal", "Optional": true }],
                    "From": [{ "触发": "版本@Completed" }]
                  },
                  {
                    "Name": "写出",
                    "Kind": "FileWrite",
                    "Parameters": { "Path": "{root}/out/version.txt", "Variables": { "root": "基准" } },
                    "Inputs": [{ "Name": "正文" }, { "Name": "基准", "Type": "Text" }],
                    "Bindings": { "基准": "@基准" },
                    "From": [{ "正文": "版本@Output" }]
                  },
                  {
                    "Name": "写出完成",
                    "Kind": "FileWrite",
                    "Parameters": { "Path": "{root}/out/completed.txt", "Variables": { "root": "基准" } },
                    "Inputs": [{ "Name": "正文" }, { "Name": "基准", "Type": "Text" }],
                    "Bindings": { "基准": "@基准" },
                    "From": [{ "正文": "再次@Output" }]
                  }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>程序不存在，命令节点停在阻塞，完成信号不触发下游。</summary>
    private const string MissingProgramFlow = """
        {
          "HostStartInputs": { "默认": { "基准": "WORKSPACE_PATH" } },
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "基准", "Type": "Text", "Mode": "Constant" }],
              
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "基准", "Type": "Text" }], "From": [ { "目标": "@目标" } ], "Bindings": { "基准": "@基准" }, "Nodes": [
                  {
                    "Name": "缺失",
                    "Kind": "Command",
                    "Parameters": { "Program": "kuroe-command-does-not-exist" },
                    "Inputs": [{ "Name": "触发", "Type": "Signal", "Optional": true }],
                    "From": [{ "触发": "@目标" }]
                  },
                  {
                    "Name": "再次",
                    "Kind": "Command",
                    "Parameters": { "Program": "dotnet", "Arguments": ["--version"] },
                    "Inputs": [{ "Name": "触发", "Type": "Signal", "Optional": true }],
                    "From": [{ "触发": "缺失@Completed" }]
                  },
                  {
                    "Name": "写出完成",
                    "Kind": "FileWrite",
                    "Parameters": { "Path": "{root}/out/completed.txt", "Variables": { "root": "基准" } },
                    "Inputs": [{ "Name": "正文" }, { "Name": "基准", "Type": "Text" }],
                    "Bindings": { "基准": "@基准" },
                    "From": [{ "正文": "再次@Output" }]
                  }
                ]
              }
            }
          ]
        }
        """;
}
