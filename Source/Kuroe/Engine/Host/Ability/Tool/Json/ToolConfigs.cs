using ErrorOr;

namespace Kuroe.Host.Ability.Tool.Json;

/// <summary>工具配置的统一装载：按格式解释全部文档，合并配置工具与其他配置段，并校验跨文档的路径重复。</summary>
public static class ToolConfigs
{
    /// <summary>解释全部配置文档，逐份收集错误，文档之间路径重复时一次给出全部重复项。</summary>
    /// <param name="formats">配置格式的注册表。</param>
    /// <param name="documents">配置文档。</param>
    /// <param name="context">解释配置时的上下文。</param>
    public static ErrorOr<ToolConfigContent> Load(
        ToolConfigFormats formats,
        IReadOnlyList<ToolConfigDocument> documents,
        ToolConfigContext context)
    {
        List<ConfiguredTool> tools = [];
        List<IToolConfigSection> sections = [];
        List<Error> errors = [];
        HashSet<string> paths = [];

        foreach (ToolConfigDocument document in documents)
        {
            IToolConfigFormat? format = formats.Find(document.FormatId);
            if (format is null)
            {
                errors.Add(ToolConfigErrors.Format(
                    $"{document.Source} 的配置格式 {document.FormatId} 未注册。"));
                continue;
            }

            ErrorOr<ToolConfigContent> loaded = format.Read(document, context);
            if (loaded.IsError)
            {
                errors.AddRange(loaded.ErrorsOrEmptyList);
                continue;
            }

            foreach (ConfiguredTool tool in loaded.Value.Tools)
            {
                if (!paths.Add(tool.Definition.Path.Value))
                {
                    errors.Add(ToolConfigErrors.Duplicate(tool.Definition.Path.Value));
                    continue;
                }

                tools.Add(tool);
            }

            sections.AddRange(loaded.Value.Sections);
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        return new ToolConfigContent(tools, sections);
    }
}