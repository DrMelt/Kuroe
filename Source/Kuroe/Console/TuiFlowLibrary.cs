using ErrorOr;
using Kuroe.Console.PortContract;
using Kuroe.Host.FlowIntegration.Library;

namespace Kuroe.Console;

/// <summary>流程库端口的实现：导入与重新读取都委托宿主既有的流程库，装配与冲突判定不在这一层。
/// 导入结果折成只含条数与说明的视图，流程库类型不出这一层。只在会话装配处接线。</summary>
/// <param name="library">宿主的流程库。</param>
internal sealed class TuiFlowLibrary(IFlowLibrary library) : IFlowLibraryPort
{
    /// <inheritdoc/>
    public ErrorOr<FlowImportView> Import(string source)
    {
        ErrorOr<FlowImport> imported = library.Import(source);

        return imported.IsError
            ? imported.ErrorsOrEmptyList
            : new FlowImportView(
                imported.Value.Target,
                imported.Value.Flows.Count,
                imported.Value.Nodes.Count,
                imported.Value.Notes);
    }

    /// <inheritdoc/>
    public ErrorOr<Success> Reload() => library.Reload();
}