using Kuroe.Presentation.Contract;

namespace Kuroe.Presentation.Tests;

/// <summary>测试兼容：对已完成或测试替身任务提供同步读法，生产层只保留异步入口。</summary>
internal static class TestCompatExtensions
{
    public static PageDocument Read(this IPageContent content, PagePath path) =>
        content.ReadAsync(path).GetAwaiter().GetResult();

    public static PageCommandOutcome Execute(this TaskCommandRouter router, PageCommandKind command, PageCommandContext context) =>
        router.ExecuteAsync(command, context).GetAwaiter().GetResult();

    public static void Start(this PageNavigator navigator) => navigator.StartAsync().GetAwaiter().GetResult();

    public static void Enter(this PageNavigator navigator, PageDescriptor page) => navigator.EnterAsync(page).GetAwaiter().GetResult();

    public static void Refresh(this PageNavigator navigator) => navigator.RefreshAsync().GetAwaiter().GetResult();

    public static void Back(this PageNavigator navigator) => navigator.BackAsync().GetAwaiter().GetResult();

    public static void Reload(this PageNavigator navigator) => navigator.ReloadAsync().GetAwaiter().GetResult();

    public static bool Apply(this PageNavigator navigator, PageMenuItem item) => navigator.ApplyAsync(item).GetAwaiter().GetResult();
}
