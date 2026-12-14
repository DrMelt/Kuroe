
namespace Kuroe.Kernel.Execution.Contract.Records;

/// <summary>收到一条需要即时呈现的过程记录。</summary>
/// <param name="entry">写入的过程记录。</param>
public delegate void ProcessRecordHandler(ProcessRecordEntry entry);

/// <summary>收到当前活动文本。</summary>
/// <param name="text">当前活动，没有活动时为空文本。</param>
public delegate void ProgressTextHandler(string text);
