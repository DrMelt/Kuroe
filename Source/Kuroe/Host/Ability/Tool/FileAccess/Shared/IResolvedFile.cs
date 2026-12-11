using System.Text;
using ErrorOr;

namespace Kuroe.Host.Ability.Tool.FileAccess.Shared;

/// <summary>已解析的文件：写入、事实与读取由文件自己控制。</summary>
public interface IResolvedFile : IResolvedEntry
{
    /// <summary>按编码写入或追加文本。父目录缺失时自动创建。</summary>
    ErrorOr<Success> Write(string content, Encoding encoding, bool append);

    /// <summary>取文件的文件系统事实。</summary>
    ErrorOr<FileMetadata> Info();

    /// <summary>打开文件读取流，调用方负责释放。</summary>
    Stream OpenRead();

    /// <summary>读取文件全部字节。</summary>
    byte[] ReadBytes();

    /// <summary>读取指定行号范围的内容，保留行尾终止符。</summary>
    ErrorOr<SourceLineReadResult> ReadRange(
        int from,
        int? to,
        int characterBudget,
        int lineCharacterBudget);

    /// <summary>读取文件末尾指定行数，保留行尾终止符与真实行号。</summary>
    ErrorOr<SourceLineReadResult> ReadTail(
        int tail,
        int characterBudget,
        int lineCharacterBudget);

    /// <summary>按原文读取文件，最多读取字符上限加一个字符。</summary>
    ErrorOr<string> ReadRaw(int characterBudget);
}