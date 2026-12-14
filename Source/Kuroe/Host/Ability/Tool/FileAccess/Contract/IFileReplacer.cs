using System.Text;
using ErrorOr;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>根目录内的批量文本替换：展开路径范围，按名称筛选文本文件，在每个文件内替换全部不重叠匹配。</summary>
public interface IFileReplacer
{
    /// <summary>在路径范围内批量替换文本。单个文件读取或写入失败时记录失败并继续处理其余文件。</summary>
    /// <param name="selection">路径范围与名称筛选。</param>
    /// <param name="replacement">替换条件与替换文本。</param>
    /// <param name="dryRun">是否只报告而不写入。</param>
    /// <param name="encodingOverride">写回编码，null 表示保留每个文件读取时的编码与 BOM。</param>
    ErrorOr<TextReplaceResult> Replace(
        FileSelection selection,
        TextReplacement replacement,
        bool dryRun,
        Encoding? encodingOverride);
}