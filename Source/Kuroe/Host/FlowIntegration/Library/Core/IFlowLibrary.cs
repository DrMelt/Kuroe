using ErrorOr;
using Kuroe.FlowDescription.Description.Contract;

namespace Kuroe.Host.FlowIntegration.Library;

/// <summary>宿主可用的流程库操作：当前流程文档、语言校验失败、文件安装导入与重新加载。</summary>
public interface IFlowLibrary
{
    /// <summary>当前流程描述文档，未经目标编译选择裁剪。状态不变时返回同一实例，状态替换时返回新实例。</summary>
    FlowDescriptionSet Document { get; }

    /// <summary>不可用流程：流程名与语言校验错误，按文件顺序。</summary>
    IReadOnlyList<FlowFailure> Failures { get; }

    /// <summary>安装节点库或流程文件并重新装配，校验失败时不写入。</summary>
    ErrorOr<FlowImport> Import(string source);

    /// <summary>从配置目录内的相对路径与文本安装节点库或流程文件，校验失败时不写入。</summary>
    ErrorOr<FlowImport> ImportText(string relativePath, string text);

    /// <summary>重新读取全部流程文件并装配，失败时保留当前状态。</summary>
    ErrorOr<Success> Reload();
}