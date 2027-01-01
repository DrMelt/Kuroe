namespace Kuroe.Host.Ability.Runner.Forgejo;

/// <summary>Forgejo 执行器写入任务记录使用的格式名。</summary>
public static class ForgejoRecordFormats
{
    /// <summary>Forgejo 操作进展。</summary>
    public const string Progress = "kuroe.record.forgejo.progress.v1";

    /// <summary>Forgejo 操作问题。</summary>
    public const string Problem = "kuroe.record.forgejo.problem.v1";
}
