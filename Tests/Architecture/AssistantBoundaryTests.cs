using Xunit;
using static Kuroe.Architecture.Tests.Support.RepositoryLayout;

namespace Kuroe.Architecture.Tests;

/// <summary>助手边界：对话宿主只依赖代码流程，不依赖图控制。</summary>
public sealed class AssistantBoundaryTests
{
    [Fact(DisplayName = "对话宿主只依赖代码流程不依赖图控制")]
    public void DialogueHostDependsOnCodeFlowNotGraphControl()
    {
        string project = Path.Combine(KuroeRoot, "Engine", "Host", "Assistant", "Core", "Kuroe.Host.Assistant.csproj");
        IReadOnlyList<string> references = ProjectReferences(project);

        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(KuroeRoot, "Engine", "Flow", "Control", "Core")));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(KuroeRoot, "Engine", "Flow", "Compilation", "Contract")));
        Assert.DoesNotContain(references, reference =>
            IsUnder(reference, Path.Combine(KuroeRoot, "Engine", "FlowDescription")));
    }

    [Fact(DisplayName = "助手把对话宿主与其代码流程分开")]
    public void AssistantSeparatesDialogueHostingFromItsCodeFlow()
    {
        string core = Path.Combine(KuroeRoot, "Engine", "Host", "Assistant", "Core");
        string dialogue = Path.Combine(core, "Dialogue");
        string flow = Path.Combine(dialogue, "Flow");

        Assert.True(File.Exists(Path.Combine(dialogue, "DialogueHost.cs")), $"{Path.Combine(dialogue, "DialogueHost.cs")} 不存在。");
        Assert.True(File.Exists(Path.Combine(dialogue, "DialogueRound.cs")), $"{Path.Combine(dialogue, "DialogueRound.cs")} 不存在。");
        Assert.False(File.Exists(Path.Combine(dialogue, "DialogueFlowControl.cs")), $"{Path.Combine(dialogue, "DialogueFlowControl.cs")} 不应存在。");
        Assert.True(File.Exists(Path.Combine(flow, "DialogueFlow.cs")), $"{Path.Combine(flow, "DialogueFlow.cs")} 不存在。");
        Assert.True(File.Exists(Path.Combine(flow, "DialogueFlowControl.cs")), $"{Path.Combine(flow, "DialogueFlowControl.cs")} 不存在。");
        Assert.True(File.Exists(Path.Combine(flow, "DialogueFlowView.cs")), $"{Path.Combine(flow, "DialogueFlowView.cs")} 不存在。");
        Assert.False(File.Exists(Path.Combine(flow, "DialogueFlowTarget.cs")), $"{Path.Combine(flow, "DialogueFlowTarget.cs")} 不应存在。");
        Assert.False(Directory.Exists(Path.Combine(core, "Flow")), $"{Path.Combine(core, "Flow")} 不应存在。");
    }

}
