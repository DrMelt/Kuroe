using ErrorOr;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.FlowIntegration.HostInput;

/// <summary>宿主开始输入表文件的新建写入：调用方给出流程与开始端口绑定，文件已存在时不覆盖。</summary>
public interface IHostStartInputsFile
{
    /// <summary>表文件的绝对路径。</summary>
    string File { get; }

    /// <summary>新建表文件并写入一条流程表项，文件已存在时返回冲突。</summary>
    ErrorOr<Success> WriteNew(
        FlowName flow,
        IReadOnlyDictionary<PortName, string> bindings);
}