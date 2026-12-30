using ErrorOr;
using FileSystem.Contract;
using Kuroe.Host.Ability.Runner.Llm;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Tool;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Host.Platform;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Host.Composition.Tool;

/// <summary>按执行创建全部工具函数：合并节点的工具变量映射，按本轮工具面动态发现 MCP 工具，给出本轮可用定义，交给各工具源创建。</summary>
internal sealed class KuroeToolFactory(
    ToolRegistry tools,
    ToolFacePolicy face,
    KuroePaths paths,
    IWorkspaceFiles files,
    McpToolProvider? mcp = null) : IToolFactory
{
    /// <inheritdoc/>
    public async ValueTask<ErrorOr<ToolProvision>> CreateAsync(
        IExecutionRequestEntry requests,
        LlmExecutionParameters parameters,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ToolPath> toolPaths = ExecutionToolPaths.For(
            parameters.Tools,
            requests.Request.OutputPorts,
            face.Paths);
        List<(ToolPath Prefix, IReadOnlyDictionary<string, string> Ports)> mappings =
        [
            .. parameters.ToolPorts
                .Select(pair => (Prefix: new ToolPath(pair.Key), Ports: pair.Value))
                .OrderByDescending(mapping => mapping.Prefix.Value.Length),
        ];

        Dictionary<string, IReadOnlyDictionary<string, ExecutionPortName>> portsByTool = tools.Definitions
            .Select(definition => (
                Definition: definition,
                Match: mappings.FirstOrDefault(mapping => mapping.Prefix.Allows(definition.Path.Value))))
            .Where(entry => entry.Match.Ports is not null)
            .ToDictionary(
                entry => entry.Definition.Path.Value,
                entry => (IReadOnlyDictionary<string, ExecutionPortName>)entry.Match.Ports.ToDictionary(
                    pair => pair.Key,
                    pair => new ExecutionPortName(pair.Value)));

        ExecutionPortAccess portAccess = new(requests.Request);
        McpWorkingContext working = new(
            paths.WorkingDirectory,
            DefaultWorkingDirectory(requests.Request.Owner),
            parameters.ToolPorts.ToDictionary(
                pair => pair.Key,
                pair => (IReadOnlyDictionary<string, string?>)pair.Value.ToDictionary(
                    variable => variable.Key,
                    variable => portAccess.Text(new ExecutionPortName(variable.Value)),
                    StringComparer.Ordinal),
                StringComparer.Ordinal));

        ErrorOr<McpToolPreparation> prepared = mcp is null
            ? McpToolPreparation.Empty
            : await mcp.PrepareAsync(toolPaths, tools.Definitions, working, cancellationToken).ConfigureAwait(false);
        if (prepared.IsError)
        {
            return prepared.ErrorsOrEmptyList;
        }

        ToolContext context = new(
            portAccess,
            portsByTool,
            requests,
            parameters.Attempt,
            parameters.MaxAttempts,
            toolPaths)
        {
            AvailableDefinitions = [.. tools.Within(toolPaths), .. prepared.Value.Definitions],
        };

        try
        {
            return new ToolProvision(
                [.. tools.Sources.SelectMany(source => source.Create(context)), .. prepared.Value.Functions],
                toolPaths)
            {
                Disposal = prepared.Value,
            };
        }
        catch
        {
            await prepared.Value.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>执行的默认工作目录：任务目录存在时取任务目录，对话等没有任务目录的执行取工作区根。</summary>
    private string DefaultWorkingDirectory(ExecutionOwnerId owner)
    {
        if (string.IsNullOrWhiteSpace(owner.Value))
        {
            return paths.WorkingDirectory;
        }

        try
        {
            string candidate = Path.GetFullPath(Path.Combine(paths.TasksDirectory, owner.Value));

            return WorkspacePath.IsUnder(paths.TasksDirectory, candidate) && files.DirectoryExists(candidate)
                ? candidate
                : paths.WorkingDirectory;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException)
        {
            return paths.WorkingDirectory;
        }
    }
}
