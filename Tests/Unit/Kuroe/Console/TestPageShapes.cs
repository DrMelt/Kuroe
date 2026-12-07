using Kuroe.Console.Presentation;

namespace Kuroe.Console.Tests;

/// <summary>用例共用的页面形态注册表：与产品装配同一处内置登记，块形态与对话形态各一种页面构造。</summary>
internal static class TestPageShapes
{
    /// <summary>登记了内置两种形态的注册表。</summary>
    public static PageShapeRegistry Registry() => PageShapeRegistry.WithBuiltInShapes().Value;
}