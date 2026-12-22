using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.FlowIntegration.Example;

/// <summary>内置流程示例：名称、说明、流程文件相对路径、流程文本与宿主开始输入绑定。</summary>
/// <param name="Name">示例名与流程名。</param>
/// <param name="Description">示例说明。</param>
/// <param name="FlowFile">配置目录内的流程文件相对路径。</param>
/// <param name="FlowText">流程文件文本。</param>
/// <param name="HostStartInputs">开始端口到宿主输入名的绑定。</param>
public sealed record FlowExample(
    string Name,
    string Description,
    string FlowFile,
    string FlowText,
    IReadOnlyDictionary<PortName, string> HostStartInputs);