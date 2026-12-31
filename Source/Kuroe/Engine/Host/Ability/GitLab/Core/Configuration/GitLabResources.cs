namespace Kuroe.Host.Ability.GitLab.Configuration;

/// <summary>一次 GitLab 操作的目标项目。</summary>
/// <param name="Namespace">项目命名空间或用户组，可含多级。</param>
/// <param name="Name">项目名。</param>
public sealed record GitLabProject(string Namespace, string Name)
{
    /// <summary>项目的完整路径，形如 group/project。</summary>
    public string FullPath => $"{Namespace}/{Name}";

    /// <summary>解析 group/project 形式，命名空间可含多级，每段只含允许字符。</summary>
    public static bool TryParse(string? text, out GitLabProject? project)
    {
        project = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string[] parts = text.Trim().Split('/');
        if (parts.Length < 2 || parts.Any(part => !IsSegment(part)))
        {
            return false;
        }

        return TryCreate(string.Join('/', parts[..^1]), parts[^1], out project);
    }

    /// <summary>按命名空间与项目名建立项目，两部分必须满足路径段规则；项目名不含斜杠。</summary>
    public static bool TryCreate(string? projectNamespace, string? name, out GitLabProject? project)
    {
        project = null;
        if (projectNamespace is null || name is null)
        {
            return false;
        }

        string namespaceText = projectNamespace.Trim();
        string nameText = name.Trim();
        if (namespaceText.Length == 0 || nameText.Length == 0)
        {
            return false;
        }

        string[] segments = namespaceText.Split('/');
        if (segments.Any(segment => !IsSegment(segment)) || !IsSegment(nameText))
        {
            return false;
        }

        project = new GitLabProject(namespaceText, nameText);

        return true;
    }

    private static bool IsSegment(string value) =>
        value.Length > 0
        && value is not ("." or "..")
        && value.All(character =>
            char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.');
}
