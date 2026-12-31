using System.Text.Json;
using Kuroe.Host.Ability.GitHub.Client;
using Kuroe.Host.Ability.GitHub.Configuration;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.GitHub.Tests;

/// <summary>GitHub 操作解析与请求构造。</summary>
public sealed class GitHubOperationsTests
{
    private static readonly GitHubRepository Repo = new("octocat", "Hello-World");

    [Fact(DisplayName = "操作名解析不区分大小写")]
    public void OperationNamesParseCaseInsensitively()
    {
        Assert.True(GitHubOperationRequests.TryParse("getpullrequest", out GitHubOperation operation));
        Assert.Equal(GitHubOperation.GetPullRequest, operation);
        Assert.False(GitHubOperationRequests.TryParse("unknown", out _));
        Assert.False(GitHubOperationRequests.TryParse(null, out _));
    }

    [Fact(DisplayName = "读取仓库构造 GET 路径")]
    public void GetRepositoryBuildsGet()
    {
        var request = GitHubOperationRequests.Build(GitHubOperation.GetRepository, Repo, new Dictionary<string, string>());

        Assert.Equal("GET", request.Value.Method);
        Assert.Equal("/repos/octocat/Hello-World", request.Value.Path);
        Assert.Null(request.Value.Body);
    }

    [Fact(DisplayName = "列 Issue 构造状态、标签与每页数量查询")]
    public void ListIssuesBuildsQuery()
    {
        var request = GitHubOperationRequests.Build(
            GitHubOperation.ListIssues,
            Repo,
            new Dictionary<string, string> { ["state"] = "closed", ["labels"] = "bug", ["perPage"] = "50" });

        Assert.Equal("GET", request.Value.Method);
        Assert.Equal("/repos/octocat/Hello-World/issues?state=closed&labels=bug&per_page=50", request.Value.Path);
    }

    [Fact(DisplayName = "非法 perPage 被拒绝")]
    public void InvalidPerPageIsRejected()
    {
        var request = GitHubOperationRequests.Build(
            GitHubOperation.ListIssues,
            Repo,
            new Dictionary<string, string> { ["perPage"] = "999" });

        request.AssertErrorCode(GitHubErrorCodes.Operation);
    }

    [Fact(DisplayName = "读取拉取请求要求正整数编号")]
    public void PullRequestRequiresPositiveNumber()
    {
        var ok = GitHubOperationRequests.Build(
            GitHubOperation.GetPullRequest,
            Repo,
            new Dictionary<string, string> { ["number"] = "7" });
        var bad = GitHubOperationRequests.Build(
            GitHubOperation.GetPullRequest,
            Repo,
            new Dictionary<string, string> { ["number"] = "0" });

        Assert.Equal("/repos/octocat/Hello-World/pulls/7", ok.Value.Path);
        bad.AssertErrorCode(GitHubErrorCodes.Operation);
    }

    [Fact(DisplayName = "创建 Issue 与评论序列化请求正文")]
    public void CreateIssueAndCommentSerializeBodies()
    {
        var issue = GitHubOperationRequests.Build(
            GitHubOperation.CreateIssue,
            Repo,
            new Dictionary<string, string> { ["title"] = "Bug", ["body"] = "详情" });
        var comment = GitHubOperationRequests.Build(
            GitHubOperation.CreateIssueComment,
            Repo,
            new Dictionary<string, string> { ["number"] = "3", ["body"] = "评论" });

        Assert.Equal("POST", issue.Value.Method);
        Assert.Equal("/repos/octocat/Hello-World/issues", issue.Value.Path);
        using JsonDocument issueJson = JsonDocument.Parse(issue.Value.Body ?? string.Empty);
        Assert.Equal("Bug", issueJson.RootElement.GetProperty("title").GetString());
        Assert.Equal("详情", issueJson.RootElement.GetProperty("body").GetString());
        Assert.Equal("/repos/octocat/Hello-World/issues/3/comments", comment.Value.Path);
        using JsonDocument commentJson = JsonDocument.Parse(comment.Value.Body ?? string.Empty);
        Assert.Equal("评论", commentJson.RootElement.GetProperty("body").GetString());
    }

    [Fact(DisplayName = "创建 Check Run 校验状态与结论")]
    public void CreateCheckRunValidatesState()
    {
        var ok = GitHubOperationRequests.Build(
            GitHubOperation.CreateCheckRun,
            Repo,
            new Dictionary<string, string>
            {
                ["name"] = "ci",
                ["headSha"] = "abc123",
                ["status"] = "completed",
                ["conclusion"] = "success",
            });
        var bad = GitHubOperationRequests.Build(
            GitHubOperation.CreateCheckRun,
            Repo,
            new Dictionary<string, string>
            {
                ["name"] = "ci",
                ["headSha"] = "abc123",
                ["status"] = "bogus",
            });
        var missingConclusion = GitHubOperationRequests.Build(
            GitHubOperation.CreateCheckRun,
            Repo,
            new Dictionary<string, string>
            {
                ["name"] = "ci",
                ["headSha"] = "abc123",
                ["status"] = "completed",
            });
        var prematureConclusion = GitHubOperationRequests.Build(
            GitHubOperation.CreateCheckRun,
            Repo,
            new Dictionary<string, string>
            {
                ["name"] = "ci",
                ["headSha"] = "abc123",
                ["status"] = "in_progress",
                ["conclusion"] = "success",
            });

        Assert.Equal("/repos/octocat/Hello-World/check-runs", ok.Value.Path);
        Assert.Contains("\"head_sha\":\"abc123\"", ok.Value.Body ?? string.Empty, StringComparison.Ordinal);
        Assert.Contains("\"conclusion\":\"success\"", ok.Value.Body ?? string.Empty, StringComparison.Ordinal);
        bad.AssertErrorCode(GitHubErrorCodes.Operation);
        missingConclusion.AssertErrorCode(GitHubErrorCodes.Operation);
        prematureConclusion.AssertErrorCode(GitHubErrorCodes.Operation);
    }

    [Fact(DisplayName = "操作不支持的字段被拒绝")]
    public void UnsupportedFieldIsRejected()
    {
        var request = GitHubOperationRequests.Build(
            GitHubOperation.GetRepository,
            Repo,
            new Dictionary<string, string> { ["title"] = "x" });

        request.AssertErrorCode(GitHubErrorCodes.Operation);
    }
}
