using Kuroe.FlowDescription.Description.Contract;
using Kuroe.Host.FlowIntegration.Library.FileSystem.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.FlowIntegration.Library;

/// <summary>流程库状态：文件集、描述文档、可用流程名与不可用流程。导入与重新加载时整体替换。</summary>
internal sealed record FlowLibraryState(
    FlowFileSet Files,
    FlowDescriptionSet Document,
    IReadOnlyList<FlowName> Available,
    IReadOnlyList<FlowFailure> Failures);
