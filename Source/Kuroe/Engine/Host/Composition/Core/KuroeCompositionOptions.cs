using FileSystem.Contract;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Connection;
using Kuroe.Host.Ability.GitHub.Client;
using Kuroe.Host.Ability.GitLab.Client;
using Kuroe.Host.Ability.Forgejo.Client;
using Kuroe.Host.Ability.Gitea.Client;
using Kuroe.Kernel.TaskModel.Persistence.FileSystem.Contract;

namespace Kuroe.Host.Composition;

/// <summary>装配选项：任务持久化开关、文件访问实现、租约工厂与时钟。</summary>
public sealed record KuroeCompositionOptions
{
    /// <summary>任务是否写存档并占用租约。开启后宿主可调用恢复服务加载存档。</summary>
    public bool PersistTasks { get; init; } = true;

    /// <summary>文件访问实现，未给出时使用系统文件访问。</summary>
    public IWorkspaceFiles? Files { get; init; }

    /// <summary>按存档目录建立任务租约的工厂，未给出时使用文件租约。</summary>
    public Func<string, ITaskLeaseStore>? LeaseStores { get; init; }

    /// <summary>打时间戳用的时钟，未给出时使用系统时钟。</summary>
    public TimeProvider? Time { get; init; }

    /// <summary>MCP 服务连接器，未给出时使用真实 MCP 客户端连接器。</summary>
    public IMcpServerConnector? McpConnector { get; init; }

    /// <summary>读取环境变量的实现，未给出时读取进程环境。GitHub App 私钥与 GitLab、Forgejo、Gitea 访问令牌按配置里的变量名读取。</summary>
    public Func<string, string?>? ReadEnvironment { get; init; }

    /// <summary>GitHub API 传输，未给出时使用系统 HttpClient。</summary>
    public IGitHubApiTransport? GitHubTransport { get; init; }

    /// <summary>GitLab API 传输，未给出时使用系统 HttpClient。</summary>
    public IGitLabApiTransport? GitLabTransport { get; init; }

    /// <summary>Forgejo API 传输，未给出时使用系统 HttpClient。</summary>
    public IForgejoApiTransport? ForgejoTransport { get; init; }

    /// <summary>Gitea API 传输，未给出时使用系统 HttpClient。</summary>
    public IGiteaApiTransport? GiteaTransport { get; init; }
}