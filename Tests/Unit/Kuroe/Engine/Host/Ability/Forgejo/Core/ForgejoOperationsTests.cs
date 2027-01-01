using ErrorOr;
using Kuroe.Host.Ability.Forgejo.Client;
using Kuroe.Host.Ability.Forgejo.Configuration;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Forgejo.Tests;

/// <summary>Forgejo 操作解析与请求构造。</summary>
public sealed class ForgejoOperationsTests
{
    private static readonly ForgejoRepository Repo = new("acme", "Hello-World");

    [Fact(DisplayName = "操作名解析不区分大小写")]
    public void OperationNamesParseCaseInsensitively()
    {
        Assert.True(ForgejoOperationRequests.TryParse("getpullrequest", out ForgejoOperation operation));
        Assert.Equal(ForgejoOperation.GetPullRequest, operation);
        Assert.False(ForgejoOperationRequests.TryParse("unknown", out _));
    }

    [Fact(DisplayName = "读取仓库分别转义拥有者与仓库名")]
    public void GetRepositoryBuildsEscapedPath()
    {
        var request = ForgejoOperationRequests.Build(ForgejoOperation.GetRepository, Repo, new Dictionary<string, string>());

        Assert.Equal("GET", request.Value.Method);
        Assert.Equal("/repos/acme/Hello-World", request.Value.Path);
    }

    [Fact(DisplayName = "列 Issue 构造状态、标签与 limit 查询")]
    public void ListIssuesBuildsQuery()
    {
        var request = ForgejoOperationRequests.Build(
            ForgejoOperation.ListIssues,
            Repo,
            new Dictionary<string, string> { ["state"] = "closed", ["labels"] = "bug", ["limit"] = "50" });

        Assert.Equal("GET", request.Value.Method);
        Assert.Equal("/repos/acme/Hello-World/issues?state=closed&labels=bug&limit=50", request.Value.Path);
    }

    [Fact(DisplayName = "非法状态与 limit 被拒绝")]
    public void InvalidListFiltersAreRejected()
    {
        AssertRejected(ForgejoOperationRequests.Build(
            ForgejoOperation.ListIssues,
            Repo,
            new Dictionary<string, string> { ["state"] = "opened" }));
        AssertRejected(ForgejoOperationRequests.Build(
            ForgejoOperation.ListIssues,
            Repo,
            new Dictionary<string, string> { ["limit"] = "999" }));
    }

    [Fact(DisplayName = "读取 Issue 与拉取请求要求正整数编号")]
    public void IssueAndPullRequestRequirePositiveNumber()
    {
        var issue = ForgejoOperationRequests.Build(
            ForgejoOperation.GetIssue,
            Repo,
            new Dictionary<string, string> { ["number"] = "7" });
        var badIssue = ForgejoOperationRequests.Build(
            ForgejoOperation.GetIssue,
            Repo,
            new Dictionary<string, string> { ["number"] = "0" });
        var pull = ForgejoOperationRequests.Build(
            ForgejoOperation.GetPullRequest,
            Repo,
            new Dictionary<string, string> { ["number"] = "9" });

        Assert.Equal("/repos/acme/Hello-World/issues/7", issue.Value.Path);
        Assert.Equal("/repos/acme/Hello-World/pulls/9", pull.Value.Path);
        badIssue.AssertErrorCode(ForgejoErrorCodes.Operation);
    }

    [Fact(DisplayName = "创建 Issue、评论、拉取请求与提交状态序列化请求正文")]
    public void CreateRequestsSerializeBodies()
    {
        var issue = ForgejoOperationRequests.Build(
            ForgejoOperation.CreateIssue,
            Repo,
            new Dictionary<string, string> { ["title"] = "Bug", ["body"] = "描述" });
        var comment = ForgejoOperationRequests.Build(
            ForgejoOperation.CreateIssueComment,
            Repo,
            new Dictionary<string, string> { ["number"] = "3", ["body"] = "评论" });
        var pull = ForgejoOperationRequests.Build(
            ForgejoOperation.CreatePullRequest,
            Repo,
            new Dictionary<string, string>
            {
                ["head"] = "feature",
                ["base"] = "main",
                ["title"] = "合并",
            });
        var status = ForgejoOperationRequests.Build(
            ForgejoOperation.CreateCommitStatus,
            Repo,
            new Dictionary<string, string>
            {
                ["sha"] = "0123456789abcdef",
                ["status"] = "success",
                ["context"] = "ci",
                ["targetUrl"] = "https://example.invalid/build",
            });

        Assert.Equal("POST", issue.Value.Method);
        Assert.Equal("/repos/acme/Hello-World/issues", issue.Value.Path);
        using System.Text.Json.JsonDocument issueJson = System.Text.Json.JsonDocument.Parse(issue.Value.Body ?? string.Empty);
        Assert.Equal("Bug", issueJson.RootElement.GetProperty("title").GetString());
        Assert.Equal("描述", issueJson.RootElement.GetProperty("body").GetString());
        Assert.Equal("/repos/acme/Hello-World/issues/3/comments", comment.Value.Path);
        Assert.Equal("/repos/acme/Hello-World/pulls", pull.Value.Path);
        using System.Text.Json.JsonDocument pullJson = System.Text.Json.JsonDocument.Parse(pull.Value.Body ?? string.Empty);
        Assert.Equal("feature", pullJson.RootElement.GetProperty("head").GetString());
        Assert.Equal("main", pullJson.RootElement.GetProperty("base").GetString());
        Assert.Equal("/repos/acme/Hello-World/statuses/0123456789abcdef", status.Value.Path);
        using System.Text.Json.JsonDocument statusJson = System.Text.Json.JsonDocument.Parse(status.Value.Body ?? string.Empty);
        Assert.Equal("success", statusJson.RootElement.GetProperty("state").GetString());
        Assert.Equal("https://example.invalid/build", statusJson.RootElement.GetProperty("target_url").GetString());
    }

    [Fact(DisplayName = "缺少必填字段与不支持字段被拒绝")]
    public void MissingAndUnsupportedFieldsAreRejected()
    {
        AssertRejected(ForgejoOperationRequests.Build(
            ForgejoOperation.CreateIssue,
            Repo,
            new Dictionary<string, string> { ["body"] = "x" }));
        AssertRejected(ForgejoOperationRequests.Build(
            ForgejoOperation.GetRepository,
            Repo,
            new Dictionary<string, string> { ["title"] = "x" }));
        AssertRejected(ForgejoOperationRequests.Build(
            ForgejoOperation.CreateCommitStatus,
            Repo,
            new Dictionary<string, string> { ["sha"] = "xyz", ["status"] = "success" }));
    }

    private static void AssertRejected(ErrorOr<ForgejoOperationRequest> result) =>
        result.AssertErrorCode(ForgejoErrorCodes.Operation);
}
