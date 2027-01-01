namespace Kuroe.Host.Ability.Runner.Gitea;

/// <summary>Gitea 执行器写入任务记录使用的格式名。</summary>
public static class GiteaRecordFormats
{
    /// <summary>Gitea 操作进展。</summary>
    public const string Progress = "kuroe.record.gitea.progress.v1";

    /// <summary>Gitea 操作问题。</summary>
    public const string Problem = "kuroe.record.gitea.problem.v1";
}
