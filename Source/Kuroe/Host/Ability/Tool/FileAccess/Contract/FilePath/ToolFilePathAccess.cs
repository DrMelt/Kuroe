using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract.FilePath;

/// <summary>文件路径参数的准入规则：在路径已确认落在边界目录内后，按白名单与黑名单收窄。
/// 条目按边界目录解析，匹配按目录段前缀，黑名单优先。不解析符号链接、目录联接点与硬链接。</summary>
/// <param name="Allow">白名单条目，为空时不限制。</param>
/// <param name="Deny">黑名单条目，命中即拒绝。</param>
public sealed record ToolFilePathAccess(IReadOnlyList<string> Allow, IReadOnlyList<string> Deny)
{
    /// <summary>条目匹配的比较规则，默认按平台文件系统规则。</summary>
    public StringComparison Comparison { get; init; } = WorkspacePath.Comparison;

    /// <summary>校验一个已解析的路径。fullPath 是绝对路径，boundaryDirectory 是边界目录，display 是错误文案里的路径文本。</summary>
    public ErrorOr<Success> Check(ResolvedPath fullPath, ResolvedPath boundaryDirectory, string display)
    {
        try
        {
            if (IsDenied(fullPath, boundaryDirectory))
            {
                return ToolErrors.Path($"路径 {display} 在黑名单内。");
            }

            if (!IsAllowed(fullPath, boundaryDirectory))
            {
                return ToolErrors.Path($"路径 {display} 不在白名单内。");
            }
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException)
        {
            return ToolErrors.Path($"路径规则条目无法解析：{ex.Message}");
        }

        return Result.Success;
    }

    /// <summary>该路径是否通过准入规则：不在黑名单内，且白名单为空或命中。规则条目无法解析时按拒绝处理。</summary>
    public bool Allows(ResolvedPath fullPath, ResolvedPath boundaryDirectory)
    {
        try
        {
            return !IsDenied(fullPath, boundaryDirectory) && IsAllowed(fullPath, boundaryDirectory);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException)
        {
            return false;
        }
    }

    /// <summary>该路径是否命中黑名单。</summary>
    private bool IsDenied(ResolvedPath fullPath, ResolvedPath boundaryDirectory) =>
        Deny.Any(entry => WorkspacePath.IsUnder(ResolvedPath.FromAbsolute(Path.GetFullPath(entry, boundaryDirectory.Value)), fullPath, Comparison));

    /// <summary>该路径是否落在白名单内，白名单为空时视为通过。</summary>
    private bool IsAllowed(ResolvedPath fullPath, ResolvedPath boundaryDirectory) =>
        Allow.Count == 0
        || Allow.Any(entry => WorkspacePath.IsUnder(ResolvedPath.FromAbsolute(Path.GetFullPath(entry, boundaryDirectory.Value)), fullPath, Comparison));
}