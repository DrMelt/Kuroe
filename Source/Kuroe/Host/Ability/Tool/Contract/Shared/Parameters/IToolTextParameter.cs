using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;

/// <summary>文本形态的参数，提供文本读取与列表标记。</summary>
public interface IToolTextParameter
{
    /// <summary>参数是文本列表。</summary>
    bool IsList { get; }

    /// <summary>这次调用给出的文本值，未给出时为空。</summary>
    IReadOnlyList<string> Values(ToolName name, ToolArguments arguments);
}