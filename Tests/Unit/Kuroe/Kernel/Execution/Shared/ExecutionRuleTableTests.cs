using ErrorOr;
using Kuroe.Kernel.Execution.Shared.Errors;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Rules;
using Xunit;

namespace Kuroe.Kernel.Execution.Shared.Tests;

/// <summary>执行规则名与规则表：名字非空白，名字在表内唯一，建立即满足不变量。</summary>
public sealed class ExecutionRuleTableTests
{
    private static readonly ExecutionExpression Holds =
        new ExecutionExpression.Port(new ExecutionPortName("正文"));

    [Fact(DisplayName = "规则名建立时去掉首尾空白")]
    public void Rule_name_is_trimmed()
    {
        ExecutionRuleName name = ExecutionRuleName.Create("  成稿  ").Value;

        Assert.Equal("成稿", name.Value);
        Assert.Equal("成稿", name.ToString());
    }

    [Theory(DisplayName = "规则名建立拒绝空白")]
    [InlineData("")]
    [InlineData("   ")]
    public void Rule_name_rejects_a_blank_name(string name)
    {
        ErrorOr<ExecutionRuleName> created = ExecutionRuleName.Create(name);

        Assert.True(created.IsError);
        Assert.Equal(ExecutionErrorCodes.Contract, created.FirstError.Code);
    }

    [Fact(DisplayName = "规则表接受名字互不相同的规则")]
    public void Table_accepts_distinct_names()
    {
        ExecutionRuleTable table = new(
        [
            new ExecutionRule(new ExecutionRuleName("成稿"), Holds),
            new ExecutionRule(new ExecutionRuleName("结论"), Holds),
        ]);

        Assert.Equal(2, table.Rules.Count);
    }

    [Fact(DisplayName = "规则表接受没有规则的输入")]
    public void Table_accepts_no_rules() =>
        Assert.Empty(ExecutionRuleTable.Create([]).Value.Rules);

    [Fact(DisplayName = "按规则项建立拒绝重复的规则名")]
    public void Create_rejects_a_repeated_name()
    {
        ErrorOr<ExecutionRuleTable> table = ExecutionRuleTable.Create(
        [
            new ExecutionRule(new ExecutionRuleName("成稿"), Holds),
            new ExecutionRule(new ExecutionRuleName("成稿"), Holds),
        ]);

        Assert.True(table.IsError);
        Assert.Equal(ExecutionErrorCodes.Contract, table.FirstError.Code);
        Assert.Contains("成稿", table.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "按规则项建立拒绝空白的规则名")]
    public void Create_rejects_a_blank_name()
    {
        ErrorOr<ExecutionRuleTable> table = ExecutionRuleTable.Create(
        [
            new ExecutionRule(new ExecutionRuleName("  "), Holds),
        ]);

        Assert.True(table.IsError);
        Assert.Equal(ExecutionErrorCodes.Contract, table.FirstError.Code);
    }

    [Fact(DisplayName = "构造拒绝重复的规则名")]
    public void Constructor_rejects_a_repeated_name() =>
        Assert.Throws<ArgumentException>(() => new ExecutionRuleTable(
        [
            new ExecutionRule(new ExecutionRuleName("成稿"), Holds),
            new ExecutionRule(new ExecutionRuleName("成稿"), Holds),
        ]));

    [Fact(DisplayName = "构造拒绝空白的规则名")]
    public void Constructor_rejects_a_blank_name() =>
        Assert.Throws<ArgumentException>(() => new ExecutionRuleTable(
        [
            new ExecutionRule(new ExecutionRuleName("  "), Holds),
        ]));
}