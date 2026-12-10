using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Host.Platform.Configuration;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

/// <summary>生效配置的状态查询工具。只读，不产生状态改动。</summary>
public sealed class SettingsKuroeInfoTool : ITool
{
    private readonly ISettingsView _settings;

    /// <summary>查看生效配置的函数定义。</summary>
    private static readonly ToolDefinition GetConfig = ToolDefinition.WithData(
        new ToolPath("KuroeInfo/GetConfig"),
        "查看生效配置：各节设置项的生效值与来源标记。",
        ToolInputSchema.Empty,
        KuroeInfoToolJson.Default.SettingsData);

    /// <summary>本载体的函数声明。</summary>
    public IReadOnlyList<ToolFunction> Functions { get; }

    /// <summary>用生效配置的只读视图建立载体。</summary>
    public SettingsKuroeInfoTool(ISettingsView settings)
    {
        _settings = settings;
        Functions = [GetConfig.BindData(Describe)];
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
