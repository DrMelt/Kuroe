using System.Text.Json;
using System.Text.Json.Nodes;
using ApiHub.Contract.Models;
using ErrorOr;
using Microsoft.Extensions.Logging;
using Kuroe.Host.Composition.Configuration.FileSystem;

namespace Kuroe.Host.Composition.Configuration.Model;

/// <summary>运行偏好，绑定自用户层的 Runtime 节。接入信息由目录提供，不在此处。
/// 各项默认值只有属性初始化器一处，用户层未写的项取它。</summary>
internal sealed record RuntimeSettings
{
    public const string SectionName = "Runtime";

    /// <summary>模型设置在用户层中的路径。</summary>
    public const string ModelPath = $"{SectionName}:{nameof(Model)}";

    /// <summary>当前选用的模型名，必须在目录中注册。空或全空白的文本视为未选择。</summary>
    public ModelName? Model { get; init; }

    /// 低于该级别的日志不产生输出。
    public LogLevel LogLevel { get; init; } = LogLevel.Warning;

    /// <summary>模型变化后旧上下文不再适用。凭据与端点变化不影响历史，会话客户端按模型接入信息重建。</summary>
    public bool InvalidatesHistory(RuntimeSettings other) => Model != other.Model;

    /// <summary>日志级别在启动时写入日志管道，改动重启后生效。</summary>
    public bool RequiresRestart(RuntimeSettings other) => LogLevel != other.LogLevel;

    /// <summary>绑定并校验该节，未写的设置项取属性初始化器的默认值。值的合法性交给 ApiHub 的值对象。</summary>
    public static ErrorOr<RuntimeSettings> From(JsonObject? section)
    {
        RuntimeSectionDto? file;
        try
        {
            file = section?.Deserialize(SettingsJson.Default.RuntimeSectionDto);
        }
        catch (JsonException ex)
        {
            return [SettingsErrors.Bind(ex.Message)];
        }

        if (file is null)
        {
            return new RuntimeSettings();
        }

        ModelName? model = null;
        if (!string.IsNullOrWhiteSpace(file.Model))
        {
            ErrorOr<ModelName> parsed = ModelName.Create(file.Model.Trim());
            if (parsed.IsError)
            {
                return parsed.ErrorsOrEmptyList;
            }

            model = parsed.Value;
        }

        RuntimeSettings defaults = new();

        return defaults with
        {
            Model = model,
            LogLevel = file.LogLevel ?? defaults.LogLevel,
        };
    }
}

/// <summary>用户层里 Runtime 节的形状。未写的项为 null，绑定成 <see cref="RuntimeSettings"/> 时取它的默认值。</summary>
internal sealed class RuntimeSectionDto
{
    public string? Model { get; set; }

    public LogLevel? LogLevel { get; set; }
}
