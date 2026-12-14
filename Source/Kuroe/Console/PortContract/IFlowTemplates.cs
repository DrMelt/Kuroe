using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Console.PortContract;

/// <summary>流程模板目录的只读入口：提交任务前从此取可选流程。展示层与命令层只经此取模板，不接触流程库服务。</summary>
internal interface IFlowTemplates
{
    /// <summary>全部流程模板，按流程库顺序。</summary>
    IReadOnlyList<FlowTemplateView> All();
}