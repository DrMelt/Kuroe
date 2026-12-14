using Kuroe.Console.Navigation;

namespace Kuroe.Console.PortContract;

/// <summary>命令执行后页面容器的去向。</summary>
internal enum PageCommandDisposition
{
    /// <summary>停留在当前页并重读内容。</summary>
    Stay,

    /// <summary>停留在当前页，不重读内容。</summary>
    Keep,

    /// <summary>返回上级页面。</summary>
    Back,

    /// <summary>进入目标页面。</summary>
    Enter,
}

/// <summary>一条页命令执行后的结果：停留、回退指定层数或进入目标页。命令只表达去向，导航由页面控制器承担。</summary>
/// <param name="Disposition">去向。</param>
/// <param name="Levels">回退的层数，其他去向为零。</param>
/// <param name="Target">进入的目标页，其他去向为空。</param>
internal sealed record PageCommandOutcome(
    PageCommandDisposition Disposition,
    int Levels = 0,
    PageDescriptor? Target = null)
{
    /// <summary>停留在当前页并重读。</summary>
    public static PageCommandOutcome Stay { get; } = new(PageCommandDisposition.Stay);

    /// <summary>停留在当前页，不重读。</summary>
    public static PageCommandOutcome Keep { get; } = new(PageCommandDisposition.Keep);

    /// <summary>回退指定层数后重读目标页，至少回退一层。</summary>
    /// <param name="levels">回退的层数。</param>
    public static PageCommandOutcome Back(int levels = 1) =>
        new(PageCommandDisposition.Back, Levels: Math.Max(1, levels));

    /// <summary>进入目标页。</summary>
    /// <param name="target">目标页。</param>
    public static PageCommandOutcome Enter(PageDescriptor target) =>
        new(PageCommandDisposition.Enter, Target: target);
}