using ErrorOr;
using Kuroe.Transport.Client.Contract;
using Kuroe.Application.Model;
using Kuroe.Presentation.Contract;

namespace Kuroe.Presentation;

/// <summary>设置层级的页面构建：设置页与设置项编辑页。只负责这一层级的段、命令与下级页。</summary>
/// <param name="settings">生效配置的端口。</param>
public sealed class SettingsPage(IClientSettings settings)
{
    /// <summary>按页面路径取设置层级的一页。</summary>
    /// <param name="keys">页面路径的层级键。</param>
    /// <param name="cancellationToken">取消标记。</param>
    public async Task<PageDocument> ReadAsync(
        IReadOnlyList<string> keys,
        CancellationToken cancellationToken = default)
    {
        if (keys.Count == 2)
        {
            return await OverviewAsync(cancellationToken).ConfigureAwait(false);
        }

        return keys.Count == 3 && PageKeys.RestOf(keys[2], PageKeys.SettingPrefix) is { Length: > 0 } path
            ? await DetailAsync(path, cancellationToken).ConfigureAwait(false)
            : PageFallbacks.Missing();
    }

    private async Task<PageDocument> OverviewAsync(CancellationToken cancellationToken)
    {
        ErrorOr<IReadOnlyList<SettingSectionView>> read = await settings.SectionsAsync(cancellationToken)
            .ConfigureAwait(false);
        return read.IsError ? PageFallbacks.Failure(read.ErrorsOrEmptyList) : OverviewOf(settings.UserLayerFile, read.Value);
    }

    /// <summary>设置页正文：给定用户层文件路径与配置节给出字段、表格与下级页。</summary>
    /// <param name="userLayerFile">用户层配置文件路径。</param>
    /// <param name="sections">配置节。</param>
    public static PageDocument OverviewOf(string userLayerFile, IReadOnlyList<SettingSectionView> sections)
    {
        List<PageDescriptor> children = [];
        List<PageTableRow> rows = [];
        foreach (SettingSectionView section in sections)
        {
            foreach (SettingEntryView entry in section.Entries)
            {
                if (!entry.Editable)
                {
                    continue;
                }

                PageDescriptor child = new(PageKeys.Setting(entry.Path), Label(entry), []);
                children.Add(child);
                rows.Add(SettingLines.Row(section.Name, entry) with { Action = PageRowAction.Open(child) });
            }
        }

        List<PageSegment> segments =
        [
            new PageSegment.Fields([SettingLines.FileField(userLayerFile)]) { Title = "配置来源" },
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

        return new PageDocument(new PageContent.BlockPage(segments)) { Children = children };
    }

    private async Task<PageDocument> DetailAsync(string path, CancellationToken cancellationToken)
    {
        ErrorOr<IReadOnlyList<SettingSectionView>> read = await settings.SectionsAsync(cancellationToken)
            .ConfigureAwait(false);
        if (read.IsError)
        {
            return PageFallbacks.Failure(read.ErrorsOrEmptyList);
        }

        SettingEntryView? entry = read.Value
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

        return new PageDocument(new PageContent.FormPage(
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

    private static string Label(SettingEntryView entry) => $"{entry.Path} · {entry.Name}";
}
