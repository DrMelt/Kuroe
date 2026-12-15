using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Host.Platform.Configuration;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

/// <summary>生效配置的状态查询工具。只读，不产生状态改动。</summary>
public sealed class SettingsKuroeInfoTool
{
    private readonly ISettingsView _settings;

    /// <summary>查看生效配置的函数定义。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("KuroeInfo/GetConfig"),
        "查看生效配置：各节设置项的生效值与来源标记。",
        ToolInputSchema.Empty,
        KuroeInfoToolJson.Default.SettingsData);

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; }

    /// <summary>用生效配置的只读视图建立工具。</summary>
    public SettingsKuroeInfoTool(ISettingsView settings)
    {
        _settings = settings;
        Function = ToolFunction.Bind(Definition, Describe);
    }

    /// <summary>配置各节的结构化概况。</summary>
    private ErrorOr<ToolPayload> Describe()
    {
        SettingsData data = new(
            _settings.UserSettingsFile,
            [
                .. _settings.Sections.Select(section => new SettingsSectionData(
                    section.Name,
                    [
                        .. section.Entries.Select(entry => new SettingsEntryData(
                            entry.Name,
                            entry.Path,
                            entry.Value,
                            entry.FromUserLayer)),
                    ])),
            ]);

        return ToolDataJson.Payload(data, KuroeInfoToolJson.Default.SettingsData);
    }
}
