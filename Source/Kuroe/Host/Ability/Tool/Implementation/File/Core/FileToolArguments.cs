using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;

namespace Kuroe.Host.Ability.Tool.Implementation.File;

/// <summary>文件工具的路径文本与互斥规则。</summary>
internal static class FileToolArguments
{
    /// <summary>路径值不能为空白，也不能以冒号开头。</summary>
    public static Error? ValidatePath(string name, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return ToolErrors.Argument($"路径参数 {name} 不能为空。");
        }

        return value.StartsWith(':')
            ? ToolErrors.Argument($"路径参数 {name} 不能以 : 开头。")
            : null;
    }

    /// <summary>逐个校验路径值。</summary>
    public static Error? ValidatePaths(string name, IReadOnlyList<string> values)
    {
        foreach (string value in values)
        {
            if (ValidatePath(name, value) is { } error)
            {
                return error;
            }
        }

        return null;
    }

    /// <summary>互斥参数至多给出一个。</summary>
    public static Error? Exclusive(params (string Name, bool Given)[] parameters)
    {
        IReadOnlyList<string> given = [.. parameters.Where(parameter => parameter.Given).Select(parameter => parameter.Name)];

        return given.Count > 1
            ? ToolErrors.Argument($"参数 {string.Join("、", given)} 只能给出一个。")
            : null;
    }
}
