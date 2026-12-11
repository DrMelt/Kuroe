using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Tools;

/// <summary>工具参数的通用约束。</summary>
public static class ToolArgumentRules
{
    /// <summary>互斥参数至多给出一个。</summary>
    public static Error? Exclusive(params (string Name, bool Given)[] parameters)
    {
        IReadOnlyList<string> given =
            [.. parameters.Where(parameter => parameter.Given).Select(parameter => parameter.Name)];

        return given.Count > 1
            ? ToolErrors.Argument($"参数 {string.Join("、", given)} 只能给出一个。")
            : null;
    }
}