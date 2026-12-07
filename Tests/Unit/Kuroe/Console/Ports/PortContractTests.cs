using ErrorOr;
using Kuroe.Console.Ports;
using Xunit;

namespace Kuroe.Console.Tests.Ports;

/// <summary>五类端口只转交宿主既有的能力：视图把宿主摘要折成只含呈现所需字段的记录，
/// 凭据原文不进入目录视图，凭据是否已设置与是否为占位符逐条给出；
/// 失败一律折成错误集合，不在此处给出文案。以纯记录与替身驱动，不接触真实会话与文件。</summary>
public sealed class PortContractTests
{
    [Fact(DisplayName = "目录视图只报凭据是否已设置，不携带凭据原文")]
    public void Catalog_view_reports_the_credential_state_only()
    {
        ProviderEntry set = new("示例提供商", "https://example.test", false);
        ProviderEntry placeholder = new("占位提供商", "https://placeholder.test", true);

        Assert.True(set.CredentialSet);
        Assert.False(placeholder.CredentialSet);
        Assert.DoesNotContain("secret", set.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact(DisplayName = "没有影响的改动三项都为假")]
    public void The_neutral_effect_touches_nothing()
    {
        ChangeEffectView effect = ChangeEffectView.None;

        Assert.False(effect.RequiresRestart);
        Assert.False(effect.InvalidatesHistory);
        Assert.False(effect.AffectsNewDialogueSessions);
    }

    [Fact(DisplayName = "会话视图把忙碌与状态分开表达，模式给出键与显示名")]
    public void Session_view_keeps_busy_apart_from_the_state()
    {
        SessionView session = StubAssistantSessions.Session("第一次对话", busy: true);

        Assert.True(session.Busy);
        Assert.Equal("read", session.ModeKey);
        Assert.Equal("只读", session.ModeLabel);
        Assert.Equal("zh-CN", session.Language);
    }

    [Fact(DisplayName = "工具条目把配置形态与参数分开给出")]
    public void Tool_entries_carry_the_configuration_and_the_parameters()
    {
        ToolCatalogEntry configured = new("file/write", "write", "写入文件", "内容*", "{{content}}");
        ToolCatalogEntry builtin = new("file/read", "read", "读取文件", "路径*", null);

        Assert.Equal("{{content}}", configured.Configuration);
        Assert.Null(builtin.Configuration);
        Assert.Equal("write", configured.Name);
        Assert.Equal("file/write", configured.Path);
    }

    [Fact(DisplayName = "设置节与设置项逐项给出规范路径、值与来源")]
    public void Setting_sections_carry_the_path_value_and_source()
    {
        SettingSectionView section = new(
            "助手",
            [new SettingEntryView("Assistant:Language", "回复语言", "zh-CN", true, "语言名称")]);

        SettingEntryView entry = Assert.Single(section.Entries);
        Assert.Equal("助手", section.Name);
        Assert.Equal("Assistant:Language", entry.Path);
        Assert.Equal("回复语言", entry.Name);
        Assert.Equal("zh-CN", entry.Value);
        Assert.True(entry.FromUserLayer);
        Assert.Equal("语言名称", entry.ValueHint);
    }

    [Fact(DisplayName = "流程导入结果只带条数与说明，不带流程库类型")]
    public void Flow_import_view_carries_counts_and_notes()
    {
        FlowImportView imported = new("流程目标", 2, 3, ["新增流程 默认"]);

        Assert.Equal("流程目标", imported.Target);
        Assert.Equal(2, imported.Flows);
        Assert.Equal(3, imported.Nodes);
        Assert.Equal(["新增流程 默认"], imported.Notes);
    }

    [Fact(DisplayName = "轮次到达事件按失败原因是否为空判定成败")]
    public void Turn_arrivals_judge_success_by_the_reasons()
    {
        Assert.True(new DialogueTurnArrival(new Kernel.Tasks.Shared.TaskId(1), []).Succeeded);
        Assert.False(new DialogueTurnArrival(
            new Kernel.Tasks.Shared.TaskId(1),
            [Error.Failure("Dialogue.Round", "失败。")]).Succeeded);
    }
}