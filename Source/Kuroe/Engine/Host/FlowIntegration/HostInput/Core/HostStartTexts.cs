using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.FlowIntegration.HostInput;

/// <summary>宿主开始端口文本表：按端口给出任务启动时确定的值。</summary>
internal sealed class HostStartTexts(IReadOnlyDictionary<PortName, string> texts) : IPortTexts
{
    /// <inheritdoc/>
    public IReadOnlyDictionary<PortName, string> Texts { get; } = texts;

    /// <inheritdoc/>
    public string? Text(PortName port) => Texts.GetValueOrDefault(port);
}