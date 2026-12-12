using Kuroe.Host.Ability.Tool.FileAccess.Output;
using Kuroe.Host.Ability.Tool.FileAccess.Shared;
using Xunit;

namespace Kuroe.Host.Ability.Tool.FileAccess.Tests;

/// <summary>按行读取：终止符识别、行号范围、文件尾与字符预算。</summary>
public sealed class SourceLineReaderTests
{
    [Fact(DisplayName = "读取带终止符的 LF 行")]
    public void Reads_lf_lines_with_terminators()
    {
        SourceLineReadResult result = Read("一\n二\n", 1, 10);

        Assert.True(result.ToBeyondEnd);
        SourceLine[] expected =
        [
            new(1, "一", NewLineStyle.Lf),
            new(2, "二", NewLineStyle.Lf),
            new(3, string.Empty, null),
        ];
        Assert.Equal(expected, result.Lines);
    }

    [Fact(DisplayName = "结束行缺失时读取到末尾")]
    public void Reads_to_the_end_when_to_is_missing()
    {
        SourceLineReadResult result = Read("一\n二\n", 1, null);

        Assert.True(result.ToBeyondEnd);
        SourceLine[] expected =
        [
            new(1, "一", NewLineStyle.Lf),
            new(2, "二", NewLineStyle.Lf),
            new(3, string.Empty, null),
        ];
        Assert.Equal(expected, result.Lines);
    }

    [Fact(DisplayName = "读取带终止符的 CRLF 行")]
    public void Reads_crlf_lines_with_terminators()
    {
        SourceLineReadResult result = Read("一\r\n二\r\n", 1, 10);

        SourceLine[] expected =
        [
            new(1, "一", NewLineStyle.CrLf),
            new(2, "二", NewLineStyle.CrLf),
            new(3, string.Empty, null),
        ];
        Assert.Equal(expected, result.Lines);
    }

    [Fact(DisplayName = "读取带终止符的 CR 行")]
    public void Reads_cr_lines_with_terminators()
    {
        SourceLineReadResult result = Read("一\r二\r", 1, 10);

        SourceLine[] expected =
        [
            new(1, "一", NewLineStyle.Cr),
            new(2, "二", NewLineStyle.Cr),
            new(3, string.Empty, null),
        ];
        Assert.Equal(expected, result.Lines);
    }

    [Fact(DisplayName = "混合文件中保留每行的终止符")]
    public void Keeps_the_terminator_of_each_line_in_a_mixed_file()
    {
        SourceLineReadResult result = Read("一\r\n二\r三\n四", 1, 10);

        SourceLine[] expected =
        [
            new(1, "一", NewLineStyle.CrLf),
            new(2, "二", NewLineStyle.Cr),
            new(3, "三", NewLineStyle.Lf),
            new(4, "四", null),
        ];
        Assert.Equal(expected, result.Lines);
    }

    [Fact(DisplayName = "保留空行")]
    public void Keeps_empty_lines()
    {
        SourceLineReadResult result = Read("一\r\n\r\n二\n", 1, 10);

        SourceLine[] expected =
        [
            new(1, "一", NewLineStyle.CrLf),
            new(2, string.Empty, NewLineStyle.CrLf),
            new(3, "二", NewLineStyle.Lf),
            new(4, string.Empty, null),
        ];
        Assert.Equal(expected, result.Lines);
    }

    [Fact(DisplayName = "没有终止符的最后一行不带换行")]
    public void Last_line_without_a_terminator_has_no_new_line()
    {
        SourceLineReadResult result = Read("一\n二", 1, 10);

        SourceLine[] expected = [new(1, "一", NewLineStyle.Lf), new(2, "二", null)];
        Assert.Equal(expected, result.Lines);
    }

    [Fact(DisplayName = "末尾终止符增加一个空行")]
    public void Trailing_terminator_adds_an_empty_line()
    {
        SourceLineReadResult result = Read("一\n", 1, 10);

        SourceLine[] expected = [new(1, "一", NewLineStyle.Lf), new(2, string.Empty, null)];
        Assert.Equal(expected, result.Lines);
        Assert.True(result.ToBeyondEnd);
    }

    [Fact(DisplayName = "读取请求的行范围")]
    public void Reads_the_requested_range()
    {
        SourceLineReadResult result = Read("一\r\n二\r\n三\r\n", 2, 3);

        SourceLine[] expected = [new(2, "二", NewLineStyle.CrLf), new(3, "三", NewLineStyle.CrLf)];
        Assert.Equal(expected, result.Lines);
        Assert.False(result.ToBeyondEnd);
    }

    [Fact(DisplayName = "起始行超出末尾时报告")]
    public void Reports_a_start_line_beyond_the_end()
    {
        SourceLineReadResult result = Read("一\r\n", 3, 3);

        Assert.True(result.ToBeyondEnd);
        Assert.Empty(result.Lines);
        Assert.Null(result.EndLine);
    }

    [Fact(DisplayName = "起始行落在末尾空行时返回该行")]
    public void A_start_line_at_the_trailing_empty_line_returns_it()
    {
        SourceLineReadResult result = Read("一\n", 2, 2);

        Assert.False(result.ToBeyondEnd);
        SourceLine line = Assert.Single(result.Lines);
        Assert.Equal(new SourceLine(2, string.Empty, null), line);
    }

    [Fact(DisplayName = "起始行在未终止的最后一行之后视为超出末尾")]
    public void A_start_line_after_an_unterminated_last_line_is_beyond_the_end()
    {
        SourceLineReadResult result = Read("一", 2, 50);

        Assert.True(result.ToBeyondEnd);
        Assert.Empty(result.Lines);
    }

    [Fact(DisplayName = "报告文件末尾")]
    public void Reports_a_file_end()
    {
        SourceLineReadResult result = Read("一\n二", 1, 10);

        Assert.True(result.ToBeyondEnd);
    }

    [Fact(DisplayName = "字符预算截断后报告文本结束行号")]
    public void Character_budget_truncation_reports_the_end_line_of_the_text()
    {
        SourceLineReadResult result = Read("一\n二\n三", 1, 10, characterBudget: 2);

        Assert.True(result.Truncated);
        Assert.Equal(1, result.EndLine);
        SourceLine line = Assert.Single(result.Lines);
        Assert.Equal(new SourceLine(1, "一", NewLineStyle.Lf), line);
    }

    [Fact(DisplayName = "字符预算先触发时不判断结束行超出文件尾")]
    public void Character_budget_truncation_does_not_report_to_beyond_end()
    {
        SourceLineReadResult result = Read("一\n二\n三", 1, 10, characterBudget: 2);

        Assert.False(result.ToBeyondEnd);
    }

    [Fact(DisplayName = "字符预算用尽后截断当前行")]
    public void Truncates_the_line_that_exceeds_the_character_budget()
    {
        SourceLineReadResult result = Read("一\r\n二\r\n", 1, 10, characterBudget: 1);

        SourceLine line = Assert.Single(result.Lines);
        Assert.Equal(new SourceLine(1, "一", null), line);
        Assert.True(result.Truncated);
        Assert.False(result.ToBeyondEnd);
        Assert.Equal(1, result.EndLine);
    }

    [Fact(DisplayName = "字符预算截断不切开代理对")]
    public void Character_budget_truncation_does_not_split_a_surrogate_pair()
    {
        SourceLineReadResult result = Read("ab𠀀c", 1, 1, characterBudget: 3);

        SourceLine line = Assert.Single(result.Lines);
        Assert.Equal("ab", line.Text);
        Assert.Null(line.Terminator);
        Assert.True(result.Truncated);
    }

    [Fact(DisplayName = "处理跨越缓冲边界的 CRLF")]
    public void Handles_crlf_across_the_buffer_boundary()
    {
        string text = new string('a', 4095) + "\r\nb";

        SourceLineReadResult result = Read(text, 1, 2);

        Assert.Equal(2, result.Lines.Count);
        Assert.Equal(4095, result.Lines[0].Text.Length);
        Assert.Equal(NewLineStyle.CrLf, result.Lines[0].Terminator);
        Assert.Equal(new SourceLine(2, "b", null), result.Lines[1]);
    }

    [Fact(DisplayName = "处理长于缓冲的行")]
    public void Handles_a_line_longer_than_the_buffer()
    {
        string text = new string('a', 5000) + "\n";

        SourceLineReadResult result = Read(text, 1, 1);

        SourceLine line = Assert.Single(result.Lines);
        Assert.Equal(5000, line.Text.Length);
        Assert.Equal(NewLineStyle.Lf, line.Terminator);
    }

    [Fact(DisplayName = "跨缓冲保留代理对")]
    public void Preserves_surrogate_pairs_across_the_buffer()
    {
        string content = new string('a', 4095) + "𠀀";
        SourceLineReadResult result = Read($"{content}\n", 1, 1);

        SourceLine line = Assert.Single(result.Lines);
        Assert.Equal(content, line.Text);
        Assert.Equal(NewLineStyle.Lf, line.Terminator);
    }

    [Fact(DisplayName = "读取空文件为一行空行")]
    public void Reads_an_empty_file_as_one_empty_line()
    {
        SourceLineReadResult result = Read(string.Empty, 1, 10);

        Assert.True(result.ToBeyondEnd);
        Assert.Equal([new SourceLine(1, string.Empty, null)], result.Lines);
        Assert.Equal(1, result.EndLine);
    }

    [Fact(DisplayName = "读取空文件的第一行时没有超出文件尾")]
    public void Reads_the_empty_line_of_an_empty_file()
    {
        SourceLineReadResult result = Read(string.Empty, 1, 1);

        Assert.False(result.ToBeyondEnd);
        Assert.Equal([new SourceLine(1, string.Empty, null)], result.Lines);
        Assert.Equal(1, result.EndLine);
    }

    [Fact(DisplayName = "尾部读取返回最后几行与真实行号")]
    public void ReadTail_returns_the_last_lines_with_actual_numbers()
    {
        SourceLineReadResult result = ReadTail("一\n二\n三\n四", 2);

        Assert.True(result.ToBeyondEnd);
        SourceLine[] expected = [new(3, "三", NewLineStyle.Lf), new(4, "四", null)];
        Assert.Equal(expected, result.Lines);
        Assert.Equal(4, result.EndLine);
    }

    [Fact(DisplayName = "尾部行数超过文件时读取全部")]
    public void ReadTail_returns_every_line_when_tail_exceeds_the_file()
    {
        SourceLineReadResult result = ReadTail("一\n二", 10);

        SourceLine[] expected = [new(1, "一", NewLineStyle.Lf), new(2, "二", null)];
        Assert.Equal(expected, result.Lines);
    }

    [Fact(DisplayName = "尾部读取保留终止符与末尾空行")]
    public void ReadTail_preserves_terminators_and_the_trailing_empty_line()
    {
        SourceLineReadResult result = ReadTail("一\r\n二\r\n", 2);

        SourceLine[] expected = [new(2, "二", NewLineStyle.CrLf), new(3, string.Empty, null)];
        Assert.Equal(expected, result.Lines);
    }

    [Fact(DisplayName = "尾部读取空文件为一行空行")]
    public void ReadTail_reads_an_empty_file_as_one_empty_line()
    {
        SourceLineReadResult result = ReadTail(string.Empty, 3);

        Assert.True(result.ToBeyondEnd);
        Assert.Equal([new SourceLine(1, string.Empty, null)], result.Lines);
        Assert.Equal(1, result.EndLine);
    }

    [Fact(DisplayName = "尾部读取超过字符预算时省略更早的行")]
    public void ReadTail_drops_earlier_lines_over_the_character_budget()
    {
        SourceLineReadResult result = ReadTail("一\n二\n三", 3, characterBudget: 4);

        Assert.True(result.Truncated);
        SourceLine[] expected = [new(2, "二", NewLineStyle.Lf), new(3, "三", null)];
        Assert.Equal(expected, result.Lines);
    }

    [Fact(DisplayName = "尾部读取只剩一行时按预算截断")]
    public void ReadTail_truncates_the_last_line_over_the_character_budget()
    {
        SourceLineReadResult result = ReadTail("一\n二二二二", 2, characterBudget: 3);

        Assert.True(result.Truncated);
        SourceLine line = Assert.Single(result.Lines);
        Assert.Equal(2, line.Number);
        Assert.Equal("二二二", line.Text);
        Assert.Null(line.Terminator);
    }

    private static SourceLineReadResult Read(
        string text,
        int from,
        int? to,
        int characterBudget = TextOutputLimit.Characters) =>
        SourceLineReader.Read(new StringReader(text), from, to, characterBudget);

    private static SourceLineReadResult ReadTail(
        string text,
        int tail,
        int characterBudget = TextOutputLimit.Characters) =>
        SourceLineReader.ReadTail(new StringReader(text), tail, characterBudget);
}