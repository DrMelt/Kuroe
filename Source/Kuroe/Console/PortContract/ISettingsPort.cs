using ErrorOr;

namespace Kuroe.Console.PortContract;

/// <summary>一个设置项：规范路径、项名、当前生效值文本、用户层是否设置了该项与取值的书写提示。</summary>
/// <param name="Path">规范路径。</param>
/// <param name="Name">项名。</param>
/// <param name="Value">当前生效值文本。</param>
/// <param name="FromUserLayer">用户层是否设置了该项。</param>
/// <param name="ValueHint">取值的书写提示，没有时为空串。</param>
internal sealed record SettingEntryView(
    string Path,
    string Name,
    string Value,
    bool FromUserLayer,
    string ValueHint = "");

/// <summary>一个配置节：节名与其中的设置项。</summary>
/// <param name="Name">节名。</param>
/// <param name="Entries">该节的设置项，按声明顺序。</param>
internal sealed record SettingSectionView(string Name, IReadOnlyList<SettingEntryView> Entries);

/// <summary>生效配置的端口：读取各节与各设置项、按路径写入或删除用户层设置，都只转交宿主既有的配置服务。
/// 值解析、校验与改动影响都由库判定，返回错误集合即动作未生效。</summary>
internal interface ISettingsPort
{
    /// <summary>用户层偏好文件的绝对路径。</summary>
    string UserLayerFile { get; }

    /// <summary>各配置节各设置项的生效值与来源。</summary>
    IReadOnlyList<SettingSectionView> Sections();

    /// <summary>该路径能否按用户层写入，模型选择由目录维护因此不可写。</summary>
    /// <param name="path">设置项路径。</param>
    bool Editable(string path);

    /// <summary>该路径是否已在用户层设置。</summary>
    /// <param name="path">设置项路径。</param>
    bool FromUserLayer(string path);

    /// <summary>写入该设置并立即生效，返回该改动的影响。</summary>
    /// <param name="path">设置项路径。</param>
    /// <param name="value">新值文本，按库的规则解析。</param>
    ErrorOr<ChangeEffectView> Set(string path, string value);

    /// <summary>删除用户层中该路径的项，返回该改动的影响。</summary>
    /// <param name="path">设置项路径。</param>
    ErrorOr<ChangeEffectView> Clear(string path);
}