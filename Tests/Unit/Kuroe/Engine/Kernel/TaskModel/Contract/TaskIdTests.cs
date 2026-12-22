using Xunit;

namespace Kuroe.Kernel.TaskModel.Contract.Tests;

/// <summary>任务键的生成、显示与引用匹配。</summary>
public sealed class TaskIdTests
{
    [Fact(DisplayName = "新键生成唯一的完整键")]
    public void NewProducesUniqueFullKeys()
    {
        TaskId[] ids = [.. Enumerable.Range(0, 1000).Select(_ => TaskId.New())];

        Assert.All(ids, id => Assert.True(TaskId.TryParse(id.Value, out _)));
        Assert.Equal(ids.Length, ids.Distinct().Count());
    }

    [Fact(DisplayName = "短键是最后八个字符")]
    public void DisplayKeyIsTheLastEightCharacters()
    {
        TaskId id = new("0123456789abcdef0123456789abcdef");

        Assert.Equal("89abcdef", id.DisplayKey);
        Assert.Equal("任务 89abcdef", id.ToString());
    }

    [Fact(DisplayName = "解析只接受完整十六进制键")]
    public void TryParseAcceptsOnlyAFullHexKey()
    {
        Assert.True(TaskId.TryParse("0123456789abcdef0123456789abcdef", out TaskId parsed));
        Assert.Equal("0123456789abcdef0123456789abcdef", parsed.Value);
        Assert.False(TaskId.TryParse("1", out _));
        Assert.False(TaskId.TryParse("0123456789abcdef0123456789abcde", out _));
        Assert.False(TaskId.TryParse("zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz", out _));
        Assert.False(TaskId.TryParse(null, out _));
    }

    [Fact(DisplayName = "短键匹配比较尾部且忽略大小写")]
    public void MatchesShortComparesTheTailIgnoringCase()
    {
        TaskId id = new("0123456789abcdef0123456789ABCDEF");

        Assert.True(id.MatchesShort("89abcdef"));
        Assert.True(id.MatchesShort("89ABCDEF"));
        Assert.False(id.MatchesShort("01234567"));
        Assert.False(id.MatchesShort(string.Empty));
    }

    [Fact(DisplayName = "固定键使用全宽十六进制值")]
    public void FixedKeysUseAFullWidthHexadecimalValue()
    {
        TaskId id = new(3);

        Assert.Equal("00000000000000000000000000000003", id.Value);
        Assert.Equal("00000003", id.DisplayKey);
        Assert.Equal("任务 00000003", id.ToString());
    }
}
