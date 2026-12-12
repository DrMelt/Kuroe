namespace Kuroe.Host.Ability.Runner.File;

/// <summary>文件执行器写入任务记录使用的标准格式名。</summary>
public static class FileRecordFormats
{
    /// <summary>文件操作进展。</summary>
    public const string Progress = "kuroe.record.file.progress.v1";

    /// <summary>文件操作问题。</summary>
    public const string Problem = "kuroe.record.file.problem.v1";
}
