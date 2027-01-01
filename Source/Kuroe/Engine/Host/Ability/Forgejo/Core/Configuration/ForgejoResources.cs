namespace Kuroe.Host.Ability.Forgejo.Configuration;

/// <summary>一次 Forgejo 操作的目标仓库。</summary>
/// <param name="Owner">仓库拥有者。</param>
/// <param name="Name">仓库名。</param>
public sealed record ForgejoRepository(string Owner, string Name)
{
    /// <summary>仓库的完整名，形如 owner/name。</summary>
    public string FullName => $"{Owner}/{Name}";

    /// <summary>解析 owner/name 形式，并校验两段只含允许字符。</summary>
    public static bool TryParse(string? text, out ForgejoRepository? repository)
    {
        repository = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string[] parts = text.Trim().Split('/');
        if (parts.Length != 2 || !IsSegment(parts[0]) || !IsSegment(parts[1]))
        {
            return false;
        }

        repository = new ForgejoRepository(parts[0], parts[1]);

        return true;
    }

    private static bool IsSegment(string value) =>
        value.Length > 0
        && value is not ("." or "..")
        && value.All(character =>
            char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.');
}
