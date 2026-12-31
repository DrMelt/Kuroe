using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.GitLab.Client;
using Kuroe.Host.Ability.GitLab.Configuration;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;

namespace Kuroe.Host.Ability.Tool.Implementation.GitLab;

/// <summary>GitLab 工具源：只创建本轮白名单内且已获声明权限的工具函数，所有操作经访问令牌访问 GitLab API。</summary>
/// <param name="client">按访问令牌调用 GitLab API 的客户端。</param>
/// <param name="permissions">已声明的 GitLab 权限；为空表示不按本地权限限制。</param>
public sealed class GitLabToolSource(
    IGitLabApiClient client,
    IReadOnlyDictionary<string, GitLabPermissionLevel>? permissions = null) : ToolSource(Entries(client, permissions))
{
    /// <summary>工具路径与对应操作。</summary>
    private static readonly (ToolPath Path, GitLabOperation Operation)[] Operations =
    [
        (new ToolPath("gitlab/read/GetProject"), GitLabOperation.GetProject),
        (new ToolPath("gitlab/read/ListIssues"), GitLabOperation.ListIssues),
        (new ToolPath("gitlab/read/GetIssue"), GitLabOperation.GetIssue),
        (new ToolPath("gitlab/read/GetMergeRequest"), GitLabOperation.GetMergeRequest),
        (new ToolPath("gitlab/write/CreateIssue"), GitLabOperation.CreateIssue),
        (new ToolPath("gitlab/write/CreateIssueNote"), GitLabOperation.CreateIssueNote),
        (new ToolPath("gitlab/write/CreateMergeRequest"), GitLabOperation.CreateMergeRequest),
    ];

    private static IReadOnlyList<ToolEntry> Entries(
        IGitLabApiClient client,
        IReadOnlyDictionary<string, GitLabPermissionLevel>? permissions)
    {
        IReadOnlyDictionary<string, GitLabPermissionLevel> granted =
            permissions ?? new Dictionary<string, GitLabPermissionLevel>(StringComparer.OrdinalIgnoreCase);

        return
        [
            .. Operations
                .Where(operation => GitLabPermissions.Allows(granted, operation.Operation))
                .Select(operation =>
                {
                    ToolDefinition definition = GitLabToolDefinitions.Definition(operation.Path, operation.Operation);
                    return new ToolEntry(
                        definition,
                        (_, _) => Function(client, definition, operation.Operation));
                }),
        ];
    }

    private static ToolFunction Function(
        IGitLabApiClient client,
        ToolDefinition definition,
        GitLabOperation operation) =>
        ToolFunction.BindAsync(
            definition,
            (arguments, cancellationToken) => CallAsync(client, operation, arguments, cancellationToken));

    private static async ValueTask<ErrorOr<ToolPayload>> CallAsync(
        IGitLabApiClient client,
        GitLabOperation operation,
        ToolCallArguments arguments,
        CancellationToken cancellationToken)
    {
        ErrorOr<GitLabArguments> read = GitLabArguments.Read(operation, arguments);
        if (read.IsError)
        {
            return read.ErrorsOrEmptyList;
        }

        if (!GitLabProject.TryCreate(read.Value.Namespace, read.Value.Project, out GitLabProject? project)
            || project is null)
        {
            return ToolErrors.Argument("项目命名空间或项目名不合法。");
        }

        ErrorOr<GitLabOperationRequest> request = GitLabOperationRequests.Build(operation, project, read.Value.Fields);
        if (request.IsError)
        {
            return [ToolErrors.Argument(request.FirstError.Description)];
        }

        ErrorOr<GitLabApiResponse> response = await client.SendAsync(
            request.Value.Method,
            request.Value.Path,
            request.Value.Body,
            cancellationToken).ConfigureAwait(false);
        if (response.IsError)
        {
            return [ToolErrors.Execute(response.FirstError.Description)];
        }

        JsonElement? json = response.Value.TryJson();
        if (json is null)
        {
            return ToolErrors.Execute("GitLab API 响应不是合法 JSON。");
        }

        return ToolDataJson.Payload(
            new GitLabToolData(
                GitLabOperationRequests.Name(operation),
                project.FullPath,
                response.Value.StatusCode,
                json.Value),
            GitLabToolJson.Default.GitLabToolData);
    }
}

/// <summary>从原始实参读取项目与操作字段。</summary>
/// <param name="Namespace">项目命名空间。</param>
/// <param name="Project">项目名。</param>
/// <param name="Fields">操作字段，键为规范字段名。</param>
internal sealed record GitLabArguments(
    string Namespace,
    string Project,
    IReadOnlyDictionary<string, string> Fields)
{
    private static readonly string[] CommonNames = ["namespace", "project"];

    /// <summary>读取项目与操作字段，缺少必填字段、出现不支持的参数或取值非法时返回错误。</summary>
    public static ErrorOr<GitLabArguments> Read(GitLabOperation operation, ToolCallArguments arguments)
    {
        IReadOnlyDictionary<string, object?> values = arguments.Values;
        string projectNamespace = Find(values, "namespace") is { } namespaceValue
            ? TextOf(namespaceValue)
            : string.Empty;
        string project = Find(values, "project") is { } projectValue
            ? TextOf(projectValue)
            : string.Empty;
        if (string.IsNullOrWhiteSpace(projectNamespace) || string.IsNullOrWhiteSpace(project))
        {
            return ToolErrors.Argument("缺少参数 namespace 或 project。");
        }

        IReadOnlyList<string> allowed = GitLabOperationRequests.FieldNames(operation);
        Dictionary<string, string> fields = new(StringComparer.Ordinal);
        foreach ((string key, object? value) in values)
        {
            if (value is null || CommonNames.Contains(key, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            string? canonical = allowed.FirstOrDefault(name => string.Equals(name, key, StringComparison.OrdinalIgnoreCase));
            if (canonical is null)
            {
                return ToolErrors.Argument($"操作 {GitLabOperationRequests.Name(operation)} 不支持参数 {key}。");
            }

            fields[canonical] = TextOf(value);
        }

        return new GitLabArguments(projectNamespace.Trim(), project.Trim(), fields);
    }

    private static object? Find(IReadOnlyDictionary<string, object?> values, string name)
    {
        foreach ((string key, object? value) in values)
        {
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        return null;
    }

    private static string TextOf(object value) =>
        value is JsonElement element
            ? element.ValueKind == JsonValueKind.String
                ? element.GetString() ?? string.Empty
                : element.GetRawText()
            : value.ToString() ?? string.Empty;
}

/// <summary>GitLab 工具的操作字段说明。</summary>
/// <param name="Name">字段名，与操作字段常量一致。</param>
/// <param name="Type">JSON schema 类型，string 或 integer。</param>
/// <param name="Description">给模型的字段说明。</param>
/// <param name="Required">是否必填。</param>
internal sealed record GitLabFieldSpec(string Name, string Type, string Description, bool Required = false);

/// <summary>GitLab 工具的装载期定义。</summary>
internal static class GitLabToolDefinitions
{
    private static readonly GitLabFieldSpec[] ListIssuesFields =
    [
        new(GitLabFieldNames.State, "string", "Issue 状态，取 opened、closed 或 all，缺省 opened"),
        new(GitLabFieldNames.Labels, "string", "逗号分隔的标签过滤"),
        new(GitLabFieldNames.PerPage, "integer", "每页数量，1 到 100"),
    ];

    private static readonly GitLabFieldSpec[] CreateIssueFields =
    [
        new(GitLabFieldNames.Title, "string", "Issue 标题", Required: true),
        new(GitLabFieldNames.Description, "string", "Issue 描述"),
    ];

    private static readonly GitLabFieldSpec[] CreateIssueNoteFields =
    [
        new(GitLabFieldNames.IssueIid, "integer", "Issue 编号，正整数", Required: true),
        new(GitLabFieldNames.Body, "string", "评论正文", Required: true),
    ];

    private static readonly GitLabFieldSpec[] CreateMergeRequestFields =
    [
        new(GitLabFieldNames.SourceBranch, "string", "合并请求源分支", Required: true),
        new(GitLabFieldNames.TargetBranch, "string", "合并请求目标分支", Required: true),
        new(GitLabFieldNames.Title, "string", "合并请求标题", Required: true),
        new(GitLabFieldNames.Description, "string", "合并请求描述"),
    ];

    /// <summary>按工具路径与操作取得定义。输入 schema 含通用参数与操作字段，调用时按同一规则校验。</summary>
    public static ToolDefinition Definition(ToolPath path, GitLabOperation operation) =>
        ToolDefinition.WithData(
            path,
            Description(operation),
            InputSchema(operation),
            GitLabToolJson.Default.GitLabToolData);

    /// <summary>操作允许的字段说明，供 schema 与参数校验共用。</summary>
    internal static IReadOnlyList<GitLabFieldSpec> Fields(GitLabOperation operation) => operation switch
    {
        GitLabOperation.GetProject => [],
        GitLabOperation.ListIssues => ListIssuesFields,
        GitLabOperation.GetIssue =>
        [
            new(GitLabFieldNames.IssueIid, "integer", "Issue 编号，正整数", Required: true),
        ],
        GitLabOperation.CreateIssue => CreateIssueFields,
        GitLabOperation.CreateIssueNote => CreateIssueNoteFields,
        GitLabOperation.GetMergeRequest =>
        [
            new(GitLabFieldNames.MergeRequestIid, "integer", "合并请求编号，正整数", Required: true),
        ],
        GitLabOperation.CreateMergeRequest => CreateMergeRequestFields,
        _ => throw new InvalidOperationException($"未知的 GitLab 操作 {operation}。"),
    };

    private static string Description(GitLabOperation operation) => operation switch
    {
        GitLabOperation.GetProject => "读取 GitLab 项目信息。",
        GitLabOperation.ListIssues => "列出 GitLab 项目的 Issue，可按 state、labels 与 perPage 筛选。",
        GitLabOperation.GetIssue => "读取 GitLab 项目内单个 Issue，需要 issueIid。",
        GitLabOperation.CreateIssue => "在 GitLab 项目创建 Issue，需要 title，可选 description。",
        GitLabOperation.CreateIssueNote => "在 GitLab Issue 上创建评论，需要 issueIid 与 body。",
        GitLabOperation.GetMergeRequest => "读取 GitLab 合并请求详情，需要 mergeRequestIid。",
        GitLabOperation.CreateMergeRequest => "在 GitLab 项目创建合并请求，需要 sourceBranch、targetBranch 与 title，可选 description。",
        _ => "GitLab 操作。",
    };

    private static ToolInputSchema InputSchema(GitLabOperation operation) => BuildSchema(operation);

    private static ToolInputSchema BuildSchema(GitLabOperation operation)
    {
        IReadOnlyList<GitLabFieldSpec> fields = Fields(operation);
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("type", "object");
            writer.WriteStartObject("properties");
            WriteProperty(writer, "namespace", "string", "项目命名空间，可含多级如 group/subgroup");
            WriteProperty(writer, "project", "string", "项目名");
            foreach (GitLabFieldSpec field in fields)
            {
                WriteProperty(writer, field.Name, field.Type, field.Description);
            }

            writer.WriteEndObject();
            writer.WriteStartArray("required");
            writer.WriteStringValue("namespace");
            writer.WriteStringValue("project");
            foreach (GitLabFieldSpec field in fields.Where(field => field.Required))
            {
                writer.WriteStringValue(field.Name);
            }

            writer.WriteEndArray();
            writer.WriteBoolean("additionalProperties", false);
            writer.WriteEndObject();
        }

        using JsonDocument document = JsonDocument.Parse(buffer.ToArray());

        return ToolInputSchema.FromJson(document.RootElement);
    }

    private static void WriteProperty(Utf8JsonWriter writer, string name, string type, string description)
    {
        writer.WriteStartObject(name);
        writer.WriteString("type", type);
        writer.WriteString("description", description);
        writer.WriteEndObject();
    }
}
