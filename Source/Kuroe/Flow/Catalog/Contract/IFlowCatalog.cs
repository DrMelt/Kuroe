using ErrorOr;
using Kuroe.FlowDescription.Definition.Contract.Flow;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Flow.Catalog.Contract;

/// <summary>运行期的流程模板查询。实现由流程实现装配提供。</summary>
public interface IFlowCatalog
{
    /// <summary>全部流程，按文件顺序。</summary>
    IReadOnlyList<FlowDefinition> All();

    /// <summary>按名取展开后的流程，不存在时返回错误。</summary>
    ErrorOr<FlowDefinition> Find(FlowName name);
}