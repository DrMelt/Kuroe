using Kuroe.Flow.Graph.Contract.StaticGraph;
using Kuroe.Flow.Library.FileSystem;
using Kuroe.FlowDescription.Description.Contract;

namespace Kuroe.Flow.Library;

/// <summary>流程库状态：文件集、描述文档、编译结果与不可用流程。导入与重新加载时整体替换。</summary>
internal sealed record FlowLibraryState(
    FlowFileSet Files,
    FlowDescriptionSet Document,
    IReadOnlyList<FlowGraph> Compiled,
    IReadOnlyList<FlowFailure> Failures);
