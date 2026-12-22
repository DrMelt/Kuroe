using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Kernel.Control.Contract;

/// <summary>宿主开始输入解析使用的开始端口：端口名、固定值与是否承载文本。</summary>
public sealed record HostStartPort(PortName Name, string? Value, bool CarriesText);