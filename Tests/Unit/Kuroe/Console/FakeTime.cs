namespace Kuroe.Console.Tests;

/// <summary>固定时钟替身：时刻由用例给出，不读真实时间。</summary>
internal sealed class FakeTime(DateTimeOffset now) : TimeProvider
{
    /// <summary>用例固定的时刻。</summary>
    public static DateTimeOffset Default { get; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>取固定时刻的时钟。</summary>
    public static FakeTime At() => new(Default);

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow() => now;
}