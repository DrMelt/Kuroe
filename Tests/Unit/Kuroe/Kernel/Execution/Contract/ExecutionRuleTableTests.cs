using ErrorOr;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Rule;
using Xunit;

namespace Kuroe.Kernel.Execution.Contract.Tests;

/// <summary>执行规则名与规则表：名字非空白，名字在表内唯一，建立即满足不变量。</summary>
public sealed class ExecutionRuleTableTests
{
    private static readonly ExecutionExpression Holds =
        new ExecutionExpression.Port(new ExecutionPortName("正文"));

    [Fact(DisplayName = "规则名建立时去掉首尾空白")]
    public void RuleNameIsTrimmed()
    {
        ExecutionRuleName name = ExecutionRuleName.Create("  成稿  ").Value;

        Assert.Equal("成稿", name.Value);
        Assert.Equal("成稿", name.ToString());
    }

    [Theory(DisplayName = "规则名建立拒绝空白")]
    [InlineData("")]
    [InlineData("   ")]
    public void RuleNameRejectsABlankName(string name)
    {
        ErrorOr<ExecutionRuleName> created = ExecutionRuleName.Create(name);

        Assert.True(created.IsError);
        Assert.Equal(ExecutionErrorCodes.Contract, created.FirstError.Code);
    }

    [Fact(DisplayName = "规则表接受名字互不相同的规则")]
    public void TableAcceptsDistinctNames()
    {
        ExecutionRuleTable table = new(
        [
            new ExecutionRule(new ExecutionRuleName("成稿"), Holds),
            new ExecutionRule(new ExecutionRuleName("结论"), Holds),
        ]);

        Assert.Equal(2, table.Rules.Count);
    }

    [Fact(DisplayName = "规则表接受没有规则的输入")]
    public void TableAcceptsNoRules() =>
        Assert.Empty(ExecutionRuleTable.Create([]).Value.Rules);

    [Fact(DisplayName = "按规则项建立拒绝重复的规则名")]
    public void CreateRejectsARepeatedName()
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
    public void CreateRejectsABlankName()
    {
        ErrorOr<ExecutionRuleTable> table = ExecutionRuleTable.Create(
        [
            new ExecutionRule(new ExecutionRuleName("  "), Holds),
        ]);

        Assert.True(table.IsError);
        Assert.Equal(ExecutionErrorCodes.Contract, table.FirstError.Code);
    }

    [Fact(DisplayName = "构造拒绝重复的规则名")]
    public void ConstructorRejectsARepeatedName() =>
        Assert.Throws<ArgumentException>(() => new ExecutionRuleTable(
        [
            new ExecutionRule(new ExecutionRuleName("成稿"), Holds),
            new ExecutionRule(new ExecutionRuleName("成稿"), Holds),
        ]));

    [Fact(DisplayName = "构造拒绝空白的规则名")]
    public void ConstructorRejectsABlankName() =>
        Assert.Throws<ArgumentException>(() => new ExecutionRuleTable(
        [
            new ExecutionRule(new ExecutionRuleName("  "), Holds),
        ]));
}