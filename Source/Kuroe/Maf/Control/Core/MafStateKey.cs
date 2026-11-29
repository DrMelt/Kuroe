namespace Kuroe.Maf.Control;

/// <summary>MAF 运行期状态键：各段先转义再连接，端口名与节点标识中的分隔字符不会产生碰撞。</summary>
internal static class MafStateKey
{
    private const char Separator = '|';

    /// <summary>拼接输入绑定或输出来源的键。</summary>
    internal static string Binding(params string[] parts) =>
        string.Join(Separator, parts.Select(Uri.EscapeDataString));
}