using Kuroe.Console.Navigation;
using Kuroe.Console.PortContract;

namespace Kuroe.Console.Presentation;

/// <summary>设置层级的页面构建：设置页与设置项编辑页。只负责这一层级的段、命令与下级页。</summary>
/// <param name="settings">生效配置的端口。</param>
internal sealed class SettingsPage(ISettingsPort settings)
{
    /// <summary>按页面路径取设置层级的一页。</summary>
    /// <param name="keys">页面路径的层级键。</param>
    public PageDocument Read(IReadOnlyList<string> keys)
    {
        if (keys.Count == 2)
        {
            return Overview();
        }

        return keys.Count == 3 && PageKeys.RestOf(keys[2], PageKeys.SettingPrefix) is { Length: > 0 } path
            ? Detail(path)
            : PageFallbacks.Missing();
    }

    /// <summary>设置页：用户层文件路径进字段段，可写设置项进一张表，下级页为各可写设置项。</summary>
    private PageDocument Overview()
    {
        IReadOnlyList<SettingSectionView> sections = settings.Sections();
        List<PageDescriptor> children = [];
        List<PageTableRow> rows = [];

        foreach (SettingSectionView section in sections)
        {
            foreach (SettingEntryView entry in section.Entries)
            {
                if (!settings.Editable(entry.Path))
                {
                    continue;
                }

                PageDescriptor child = new(PageKeys.Setting(entry.Path), Label(entry), []);
                children.Add(child);
                rows.Add(SettingLines.Row(section.Name, entry) with
                {
                    Action = PageRowAction.Open(child),
                });
            }
        }

        List<PageSegment> segments =
        [
            new PageSegment.Fields([SettingLines.FileField(settings.UserLayerFile)]) { Title = "配置来源" },
        ];
        if (rows.Count == 0)
        {
            segments.Add(new PageSegment.Text([PageLine.Hint(SettingLines.NoEntries)]));
        }
        else
        {
            segments.Add(new PageSegment.Table(new PageTable(SettingLines.Columns, rows))
            {
                Title = SettingLines.TableTitle,
                ScrollsWithRegion = true,
            });
        }

        return new PageDocument(new PageViewModel.BlockPage(segments))
        {
            Children = children,
        };
    }

    /// <summary>设置项编辑页：路径、项名、当前值与来源作为只读项，新值作为可编辑项进正文表单；
    /// 用户层已设置时另有删除命令。</summary>
    private PageDocument Detail(string path)
    {
        SettingEntryView? entry = settings.Sections()
            .SelectMany(section => section.Entries)
            .FirstOrDefault(candidate => string.Equals(candidate.Path, path, StringComparison.Ordinal));
        if (entry is null)
        {
            return PageFallbacks.Missing();
        }

        List<PageSegment> segments = [];
        IReadOnlyList<PageLine> notes = SettingLines.DetailNotes(entry);
        if (notes.Count > 0)
        {
            segments.Add(new PageSegment.Text(notes));
        }

        return new PageDocument(new PageViewModel.FormPage(
            segments,
            new PageForm(
                PageKeys.Setting(entry.Path),
                SettingLines.FormTitle,
                SettingLines.DetailItems(entry),
                PageCommand.SetSetting,
                SettingLines.EditHint)))
        {
            Commands = entry.FromUserLayer ? [PageCommand.ClearSetting] : [],
            Children = [],
        };
    }

    /// <summary>设置项下级页的页名：路径与项名。</summary>
    private static string Label(SettingEntryView entry) => $"{entry.Path} · {entry.Name}";
}