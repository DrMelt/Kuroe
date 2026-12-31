using Kuroe.Host.Ability.GitHub.Client;
using Kuroe.Kernel.Execution.Contract.Request;

namespace Kuroe.Host.Ability.Runner.GitHub;

/// <summary>GitHub 执行参数：操作、仓库、安装标识与操作字段，字段值可在路径模板或正文模板里引用。</summary>
public sealed record GitHubExecutionParameters : IExecutionParameters
{
    /// <summary>要执行的 GitHub 操作。</summary>
    public required GitHubOperation Operation { get; init; }

    /// <summary>仓库拥有者。</summary>
    public required string Owner { get; init; }

    /// <summary>仓库名。</summary>
    public required string Repository { get; init; }

    /// <summary>安装标识，省略时使用配置默认安装。</summary>
    public long? InstallationId { get; init; }

    /// <summary>操作字段值，按字段名给出，可含占位符。</summary>
    public IReadOnlyDictionary<string, string> Fields { get; init; } = new Dictionary<string, string>();

    /// <summary>字段到输入端口的映射，占位符按它取值。</summary>
    public IReadOnlyDictionary<string, string> Variables { get; init; } = new Dictionary<string, string>();
}
