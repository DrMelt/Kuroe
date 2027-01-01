using Kuroe.Host.Ability.Gitea.Client;
using Kuroe.Kernel.Execution.Contract.Request;

namespace Kuroe.Host.Ability.Runner.Gitea;

/// <summary>Gitea 执行参数：操作、仓库、操作字段与字段变量，字段值可在正文模板里引用。</summary>
public sealed record GiteaExecutionParameters : IExecutionParameters
{
    /// <summary>要执行的 Gitea 操作。</summary>
    public required GiteaOperation Operation { get; init; }

    /// <summary>仓库拥有者。</summary>
    public required string Owner { get; init; }

    /// <summary>仓库名。</summary>
    public required string Repository { get; init; }

    /// <summary>操作字段值，按字段名给出，可含占位符。</summary>
    public IReadOnlyDictionary<string, string> Fields { get; init; } = new Dictionary<string, string>();

    /// <summary>字段到输入端口的映射，占位符按它取值。</summary>
    public IReadOnlyDictionary<string, string> Variables { get; init; } = new Dictionary<string, string>();
}
