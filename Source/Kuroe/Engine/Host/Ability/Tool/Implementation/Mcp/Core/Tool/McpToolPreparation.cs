using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Tool;

/// <summary>一次执行动态发现的 MCP 工具：可用定义、函数与本轮连接。连接在本次执行结束时释放。</summary>
public sealed class McpToolPreparation : IAsyncDisposable
{
    private readonly IReadOnlyList<IAsyncDisposable> _sessions;
    private int _disposed;

    internal McpToolPreparation(
        IReadOnlyList<ToolDefinition> definitions,
        IReadOnlyList<ToolFunction> functions,
        IReadOnlyList<IAsyncDisposable> sessions)
    {
        Definitions = definitions;
        Functions = functions;
        _sessions = sessions;
    }

    /// <summary>本轮放行的动态工具定义，按服务与工具的发现顺序排列。</summary>
    public IReadOnlyList<ToolDefinition> Definitions { get; }

    /// <summary>本轮放行的动态工具函数。</summary>
    public IReadOnlyList<ToolFunction> Functions { get; }

    /// <summary>不产生任何工具与连接的空准备结果。</summary>
    public static McpToolPreparation Empty { get; } = new([], [], []);

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        foreach (IAsyncDisposable session in _sessions.Reverse())
        {
            try
            {
                await session.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception)
            {
                // 释放失败不影响执行结果与其余连接的释放。
            }
        }
    }
}
