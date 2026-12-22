namespace Kuroe.Host.FlowIntegration.Library.FileSystem.Contract;

/// <summary>一次导入的安装计划：安装后的文件、源文件文本与是否原地安装。</summary>
/// <param name="File">安装后的文件，路径是配置目录内的目标路径。</param>
/// <param name="Text">源文件文本，安装时原样写入。</param>
/// <param name="InPlace">源文件已经是目标文件，不需要写入。</param>
public sealed record FlowFileInstall(
    FlowSourceFile File,
    string Text,
    bool InPlace);
