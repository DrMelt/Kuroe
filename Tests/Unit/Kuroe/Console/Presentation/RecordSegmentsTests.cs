using ErrorOr;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Shared.Records;
using Kuroe.Kernel.Presentation.Shared;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>过程记录的内容构建：已登记格式给出表现段，条目原文同时保留。</summary>
public sealed class RecordSegmentsTests
{
    private static readonly DateTimeOffset At = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "已登记格式给出表现段并保留条目原文")]
    public void Registered_format_adds_section_and_keeps_entry_text()
    {
        ProcessRecordPresentationCatalog catalog = new();
        Assert.False(catalog.Register(new Presenter()).IsError);
        ProcessRecordEntry entry = new(At, ProcessRecordLevel.Information, Presenter.RecordFormat, "标签", "原文");

        IReadOnlyList<PageSegment> segments = RecordSegments.Of([entry], catalog);

        Assert.Equal(2, segments.Count);
        Assert.Contains(segments, segment => segment is PageSegment.Text text
            && text.Lines.Any(line => line.Text.Contains("结构化", StringComparison.Ordinal)));
        Assert.Contains(segments, segment => segment is PageSegment.Text text
            && text.Lines.Any(line => line.Text.Contains("原文", StringComparison.Ordinal)));
    }

    [Fact(DisplayName = "未登记格式只给出条目原文")]
    public void Unregistered_format_falls_back_to_entry_text()
    {
        ProcessRecordPresentationCatalog catalog = new();
        ProcessRecordEntry entry = new(At, ProcessRecordLevel.Information, "test.unregistered.v1", "标签", "原文");

        PageSegment.Text segment = Assert.IsType<PageSegment.Text>(Assert.Single(RecordSegments.Of([entry], catalog)));

        Assert.Contains(segment.Lines, line => line.Text.Contains("原文", StringComparison.Ordinal));
    }

    private sealed class Presenter : IProcessRecordPresenter
    {
        public const string RecordFormat = "test.record.v1";

        public string Format => RecordFormat;

        public ErrorOr<FlowPresentationSection> Present(ProcessRecordEntry entry) =>
            new FlowPresentationSection("结构", [new FlowSectionElement.Text(["结构化"])]);
    }
}
