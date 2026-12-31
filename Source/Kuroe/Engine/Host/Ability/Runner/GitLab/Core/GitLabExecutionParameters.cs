using Kuroe.Host.Ability.GitLab.Client;
using Kuroe.Kernel.Execution.Contract.Request;

namespace Kuroe.Host.Ability.Runner.GitLab;

/// <summary>GitLab 执行参数：操作、项目、操作字段与字段变量，字段值可在正文模板里引用。</summary>
public sealed record GitLabExecutionParameters : IExecutionParameters
{
    /// <summary>要执行的 GitLab 操作。</summary>
    public required GitLabOperation Operation { get; init; }

    /// <summary>项目命名空间。</summary>
    public required string Namespace { get; init; }

    /// <summary>项目名。</summary>
    public required string Project { get; init; }

    /// <summary>操作字段值，按字段名给出，可含占位符。</summary>
    public IReadOnlyDictionary<string, string> Fields { get; init; } = new Dictionary<string, string>();

    /// <summary>字段到输入端口的映射，占位符按它取值。</summary>
    public IReadOnlyDictionary<string, string> Variables { get; init; } = new Dictionary<string, string>();
}
