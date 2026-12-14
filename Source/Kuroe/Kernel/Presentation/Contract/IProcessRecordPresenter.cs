using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Records;

namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>过程记录条目的展示提供者：一种记录格式对应一个提供者，把条目的载荷解码为表现段。</summary>
public interface IProcessRecordPresenter
{
    /// <summary>本提供者负责的记录格式，全目录内唯一。</summary>
    string Format { get; }

    /// <summary>把一条过程记录解码为表现段，载荷不可解码时返回错误。</summary>
    ErrorOr<FlowPresentationSection> Present(ProcessRecordEntry entry);
}
