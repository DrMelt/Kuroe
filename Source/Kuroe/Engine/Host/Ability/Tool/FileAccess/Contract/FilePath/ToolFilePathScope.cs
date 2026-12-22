using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract.FilePath;

/// <summary>文件路径参数的解析范围：实参按基准目录解析，解析结果必须落在边界目录内。
/// 白名单与黑名单在边界目录范围内收窄。</summary>
/// <param name="baseDirectory">实参的解析基准目录。</param>
/// <param name="boundaryDirectory">允许的边界目录，两个目录都是绝对路径。</param>
/// <param name="boundaryName">边界目录名，错误文案使用。</param>
public sealed class ToolFilePathScope(ResolvedPath baseDirectory, ResolvedPath boundaryDirectory, string boundaryName)
{
    private readonly ResolvedPath _baseDirectory = baseDirectory;
    private readonly ResolvedPath _boundaryDirectory = boundaryDirectory;
    private readonly string _boundaryName = boundaryName;

    /// <summary>把路径解析为边界目录内的绝对路径。越界、不可解析或不符合准入规则时给出错误。</summary>
    public ErrorOr<ResolvedPath> Resolve(PathArgument path, ToolFilePathAccess? access = null)
    {
        string full;
        try
        {
            full = Path.GetFullPath(path.Value, _baseDirectory.Value);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException)
        {
            return ToolErrors.Path($"路径 {path.Value} 无法解析：{ex.Message}");
        }

        ResolvedPath resolved = ResolvedPath.FromAbsolute(full);
        ErrorOr<Success> verified = Verify(resolved, access, path.Value);

        return verified.IsError ? verified.ErrorsOrEmptyList : resolved;
    }

    /// <summary>校验已解析路径：必须落在边界目录内并通过准入规则。</summary>
    /// <param name="path">已解析的绝对路径。</param>
    /// <param name="access">路径准入规则，null 时只检查边界。</param>
    /// <param name="display">错误文案里的路径文本，省略时使用绝对路径。</param>
    public ErrorOr<Success> Verify(
        ResolvedPath path,
        ToolFilePathAccess? access = null,
        string? display = null)
    {
        if (string.IsNullOrWhiteSpace(path.Value))
        {
            return ToolErrors.Argument("路径不能为空。");
        }

        string shown = display ?? path.Value;
        if (!WorkspacePath.IsUnder(_boundaryDirectory, path))
        {
            return ToolErrors.Path($"路径 {shown} 不在{_boundaryName}内。");
        }

        if (access is not null)
        {
            ErrorOr<Success> checkedValue = access.Check(path, _boundaryDirectory, shown);
            if (checkedValue.IsError)
            {
                return checkedValue.ErrorsOrEmptyList;
            }
        }

        return Result.Success;
    }
}