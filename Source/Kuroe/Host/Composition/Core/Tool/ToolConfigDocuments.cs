using System.Text;
using ErrorOr;
using FileSystem.Contract;
using Kuroe.Host.Ability.Tool.Json;

namespace Kuroe.Host.Composition.Tool;

/// <summary>工具配置的读取：按注册的格式标识在配置目录查找文件，读出配置文档。文件不存在时不产出文档。</summary>
internal static class ToolConfigDocuments
{
    /// <summary>读出全部已注册格式的配置文档，读取失败时一次给出全部错误。</summary>
    /// <param name="formats">配置格式的注册表。</param>
    /// <param name="files">文件访问端口。</param>
    /// <param name="configDirectory">配置目录，文件按格式标识在其中查找。</param>
    internal static ErrorOr<IReadOnlyList<ToolConfigDocument>> Read(
        ToolConfigFormats formats,
        IWorkspaceFiles files,
        string configDirectory)
    {
        List<ToolConfigDocument> documents = [];
        List<Error> errors = [];

        foreach (string formatId in formats.Formats.Select(format => format.Id))
        {
            string file = Path.Combine(configDirectory, formatId);
            if (!files.FileExists(file))
            {
                continue;
            }

            string text;
            try
            {
                using StreamReader reader = new(
                    files.OpenRead(file),
                    Encoding.UTF8,
                    detectEncodingFromByteOrderMarks: true);
                text = reader.ReadToEnd();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add(ToolConfigErrors.Read(file, ex.Message));
                continue;
            }

            documents.Add(new ToolConfigDocument(formatId, file, text));
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        return documents;
    }
}