namespace Kuroe.Host.FlowIntegration.Examples;

/// <summary>一次示例安装创建的文件。</summary>
/// <param name="FlowFile">流程文件的绝对路径。</param>
/// <param name="HostStartInputsFile">宿主开始输入表的绝对路径。</param>
public sealed record FlowExampleInstall(
    string FlowFile,
    string HostStartInputsFile);