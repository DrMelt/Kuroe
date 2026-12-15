using ErrorOr;

namespace Kuroe.Host.FlowIntegration.Library.FileSystem.Contract;

/// <summary>流程库的存储端口：读取流程文件集、计算导入安装计划与写入安装目标。</summary>
public interface IFlowStore
{
    /// <summary>读取全部流程文件，排除路径用于导入时替换目标文件；目录不存在或没有匹配文件时为空。</summary>
    ErrorOr<FlowFileSet?> Load(string? excludePath = null);

    /// <summary>读取导入源文件并计算安装目标。</summary>
    ErrorOr<FlowFileInstall> ReadInstallSource(string source);

    /// <summary>从配置目录内的相对路径与文本计算安装计划。</summary>
    ErrorOr<FlowFileInstall> ReadInstallText(string relativePath, string text);

    /// <summary>写入安装目标。</summary>
    ErrorOr<Success> Write(string target, string text);
}
