using Kuroe.Host.Ability.GitLab.Client;
using Kuroe.Host.Ability.GitLab.Configuration;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.GitLab.Tests;

/// <summary>GitLab 操作解析与请求构造。</summary>
public sealed class GitLabOperationsTests
{
    private static readonly GitLabProject Project = new("group/sub", "Hello-World");

    [Fact(DisplayName = "操作名解析不区分大小写")]
    public void OperationNamesParseCaseInsensitively()
    {
        Assert.True(GitLabOperationRequests.TryParse("getmergerequest", out GitLabOperation operation));
        Assert.Equal(GitLabOperation.GetMergeRequest, operation);
        Assert.False(GitLabOperationRequests.TryParse("unknown", out _));
    }

    [Fact(DisplayName = "读取项目构造转义后的项目路径")]
    public void GetProjectBuildsEscapedPath()
    {
        var request = GitLabOperationRequests.Build(GitLabOperation.GetProject, Project, new Dictionary<string, string>());

        Assert.Equal("GET", request.Value.Method);
        Assert.Equal("/projects/group%2Fsub%2FHello-World", request.Value.Path);
    }

    [Fact(DisplayName = "列 Issue 构造状态、标签与每页数量查询")]
    public void ListIssuesBuildsQuery()
    {
        var request = GitLabOperationRequests.Build(
            GitLabOperation.ListIssues,
            Project,
            new Dictionary<string, string> { ["state"] = "closed", ["labels"] = "bug", ["perPage"] = "50" });

        Assert.Equal("GET", request.Value.Method);
        Assert.Equal("/projects/group%2Fsub%2FHello-World/issues?state=closed&labels=bug&per_page=50", request.Value.Path);
    }

    [Fact(DisplayName = "非法状态与 perPage 被拒绝")]
    public void InvalidListFiltersAreRejected()
    {
        AssertRejected(GitLabOperationRequests.Build(
            GitLabOperation.ListIssues,
            Project,
            new Dictionary<string, string> { ["state"] = "open" }));
        AssertRejected(GitLabOperationRequests.Build(
            GitLabOperation.ListIssues,
            Project,
            new Dictionary<string, string> { ["perPage"] = "999" }));
    }

    [Fact(DisplayName = "读取 Issue 与合并请求要求正整数编号")]
    public void IssueAndMergeRequestRequirePositiveIid()
    {
        var issue = GitLabOperationRequests.Build(
            GitLabOperation.GetIssue,
            Project,
            new Dictionary<string, string> { ["issueIid"] = "7" });
        var badIssue = GitLabOperationRequests.Build(
            GitLabOperation.GetIssue,
            Project,
            new Dictionary<string, string> { ["issueIid"] = "0" });
        var merge = GitLabOperationRequests.Build(
            GitLabOperation.GetMergeRequest,
            Project,
            new Dictionary<string, string> { ["mergeRequestIid"] = "9" });

        Assert.Equal("/projects/group%2Fsub%2FHello-World/issues/7", issue.Value.Path);
        Assert.Equal("/projects/group%2Fsub%2FHello-World/merge_requests/9", merge.Value.Path);
        badIssue.AssertErrorCode(GitLabErrorCodes.Operation);
    }

    [Fact(DisplayName = "创建 Issue、评论与合并请求序列化请求正文")]
    public void CreateRequestsSerializeBodies()
    {
        var issue = GitLabOperationRequests.Build(
            GitLabOperation.CreateIssue,
            Project,
            new Dictionary<string, string> { ["title"] = "Bug", ["description"] = "描述" });
        var note = GitLabOperationRequests.Build(
            GitLabOperation.CreateIssueNote,
            Project,
            new Dictionary<string, string> { ["issueIid"] = "3", ["body"] = "评论" });
        var merge = GitLabOperationRequests.Build(
            GitLabOperation.CreateMergeRequest,
            Project,
            new Dictionary<string, string>
            {
                ["sourceBranch"] = "feature",
                ["targetBranch"] = "main",
                ["title"] = "合并",
            });

        Assert.Equal("POST", issue.Value.Method);
        Assert.Equal("/projects/group%2Fsub%2FHello-World/issues", issue.Value.Path);
        using System.Text.Json.JsonDocument issueJson = System.Text.Json.JsonDocument.Parse(issue.Value.Body ?? string.Empty);
        Assert.Equal("Bug", issueJson.RootElement.GetProperty("title").GetString());
        Assert.Equal("描述", issueJson.RootElement.GetProperty("description").GetString());
        Assert.Equal("/projects/group%2Fsub%2FHello-World/issues/3/notes", note.Value.Path);
        Assert.Equal("/projects/group%2Fsub%2FHello-World/merge_requests", merge.Value.Path);
        using System.Text.Json.JsonDocument mergeJson = System.Text.Json.JsonDocument.Parse(merge.Value.Body ?? string.Empty);
        Assert.Equal("feature", mergeJson.RootElement.GetProperty("source_branch").GetString());
        Assert.Equal("main", mergeJson.RootElement.GetProperty("target_branch").GetString());
    }

    [Fact(DisplayName = "缺少必填字段与不支持字段被拒绝")]
    public void MissingAndUnsupportedFieldsAreRejected()
    {
        AssertRejected(GitLabOperationRequests.Build(
            GitLabOperation.CreateIssue,
            Project,
            new Dictionary<string, string> { ["description"] = "x" }));
        AssertRejected(GitLabOperationRequests.Build(
            GitLabOperation.GetProject,
            Project,
            new Dictionary<string, string> { ["title"] = "x" }));
    }

    private static void AssertRejected(ErrorOr.ErrorOr<GitLabOperationRequest> result) =>
        result.AssertErrorCode(GitLabErrorCodes.Operation);
}
