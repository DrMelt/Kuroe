using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.Time.Tests;

/// <summary>系统时间工具：返回当地时间并附带 UTC 偏移。</summary>
public sealed class TimeToolTests
{
    [Fact(DisplayName = "本地时间输出携带 UTC 偏移")]
    public void GetLocalTime_output_carries_utc_offset()
    {
        TimeZoneInfo zone = TimeZoneInfo.CreateCustomTimeZone("UTC+08", TimeSpan.FromHours(8), "UTC+08", "UTC+08");
        TimeTool tool = new(new FixedClock(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(8)), zone));

        ErrorOr<ToolPayload> output = tool.Functions.Single().Invoke(new ToolCallArguments(new Dictionary<string, object?>()));

        Assert.Equal("2026-01-02 03:04:05", output.Value.Data.GetProperty("localTime").GetString());
        Assert.Equal("+08:00", output.Value.Data.GetProperty("timeZone").GetString());
        Assert.Equal(480, output.Value.Data.GetProperty("utcOffsetMinutes").GetInt32());
    }

    /// <summary>固定时刻与时区的时钟。</summary>
    private sealed class FixedClock(DateTimeOffset utcNow, TimeZoneInfo localTimeZone) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow.ToUniversalTime();

        public override TimeZoneInfo LocalTimeZone => localTimeZone;
    }
}
