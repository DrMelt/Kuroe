using ErrorOr;

namespace Kuroe.Host.FlowIntegration.Examples;

/// <summary>内置流程示例的目录与安装入口。</summary>
public interface IFlowExamples
{
    /// <summary>全部内置示例。</summary>
    IReadOnlyList<FlowExample> All { get; }

    /// <summary>安装指定示例。工作目录已有配置时返回错误且不写入。</summary>
    ErrorOr<FlowExampleInstall> Install(string name);
}