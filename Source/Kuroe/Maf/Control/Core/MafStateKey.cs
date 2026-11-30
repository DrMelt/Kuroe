using Kuroe.Maf.Definition;

namespace Kuroe.Maf.Control;

/// <summary>MAF 运行期状态键：各段先转义再连接，端口名与节点标识中的分隔字符不会产生碰撞。</summary>
internal static class MafStateKey
{
    private const char Separator = '|';

    /// <summary>拼接输入绑定或输出来源的键。</summary>
    internal static string Binding(params string[] parts) =>
        string.Join(Separator, parts.Select(Uri.EscapeDataString));

    /// <summary>节点输入侧状态作用域。</summary>
    internal static string InputScope(MafNodeId id) => $"maf:{id.Value}:inputs";

    /// <summary>节点元状态作用域。</summary>
    internal static string MetaScope(MafNodeId id) => $"maf:{id.Value}:meta";

    /// <summary>来源发布版本的键。</summary>
    internal static string Revision(string source) => $"rev:{source}";

    /// <summary>当前实例轮次内的执行次数键。</summary>
    internal static string ExecutionCount(int round) => $"count:{round}";

    /// <summary>当前实例轮次内的发布标记键。</summary>
    internal static string Published(int round) => $"published:{round}";

    /// <summary>步骤产出的全局版本键。</summary>
    internal const string OutputRevision = "output-revision";
}