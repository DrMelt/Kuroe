using ErrorOr;

namespace Kuroe.Flow.Library;

/// <summary>宿主可用的流程库操作：不可用流程、文件安装导入与重新加载。</summary>
public interface IFlowLibrary
{
    /// <summary>不可用流程：流程名与编译错误，按文件顺序。</summary>
    IReadOnlyList<FlowFailure> Failures { get; }

    /// <summary>安装节点库或流程文件并重新装配，校验失败时不写入。</summary>
    ErrorOr<FlowImport> Import(string source);

    /// <summary>从配置目录内的相对路径与文本安装节点库或流程文件，校验失败时不写入。</summary>
    ErrorOr<FlowImport> ImportText(string relativePath, string text);

    /// <summary>重新读取全部流程文件并装配，失败时保留当前状态。</summary>
    ErrorOr<Success> Reload();
}