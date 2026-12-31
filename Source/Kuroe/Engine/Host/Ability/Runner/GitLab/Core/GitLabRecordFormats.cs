namespace Kuroe.Host.Ability.Runner.GitLab;

/// <summary>GitLab 执行器写入任务记录使用的格式名。</summary>
public static class GitLabRecordFormats
{
    /// <summary>GitLab 操作进展。</summary>
    public const string Progress = "kuroe.record.gitlab.progress.v1";

    /// <summary>GitLab 操作问题。</summary>
    public const string Problem = "kuroe.record.gitlab.problem.v1";
}
