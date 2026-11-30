using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Maf.Definition;
using Xunit;

namespace Kuroe.Maf.Control.Tests;

/// <summary>检查点 JSON 上下文：消息与工作流状态值由源生成类型信息覆盖。</summary>
public sealed class MafCheckpointJsonTests
{
    [Fact(DisplayName = "检查点上下文覆盖消息与状态类型")]
    public void Context_covers_checkpoint_types()
    {
        JsonSerializerOptions options = MafCheckpointJson.Default.Options;
        Type[] types =
        [
            typeof(MafStartMessage),
            typeof(MafStepMessage),
            typeof(MafContextValue[]),
            typeof(bool),
            typeof(int),
            typeof(long),
            typeof(string),
        ];

        foreach (Type type in types)
        {
            Assert.NotNull(options.GetTypeInfo(type));
        }
    }

    [Fact(DisplayName = "检查点上下文往返步骤消息")]
    public void Context_round_trips_step_message()
    {
        MafStepMessage message = new(
            new MafNodeId("上游"),
            [
                new MafStepOutput(new MafNodeId("上游"), new PortName("输出"), "文本")
                {
                    Fires = false,
                    Context = [new MafContextValue(new PortName("上下文"), "内容", "来源")],
                    Revision = 7,
                },
            ])
        {
            Revision = 7,
        };
        JsonTypeInfo<MafStepMessage> info = MafCheckpointJson.Default.MafStepMessage;

        string json = JsonSerializer.Serialize(message, info);
        MafStepMessage? roundTripped = JsonSerializer.Deserialize(json, info);

        Assert.NotNull(roundTripped);
        Assert.Equal(message.Step, roundTripped.Step);
        Assert.Equal(message.Revision, roundTripped.Revision);
        MafStepOutput output = Assert.Single(roundTripped.Outputs);
        Assert.Equal("上游", output.Step.Value);
        Assert.Equal("输出", output.Port.Value);
        Assert.Equal("文本", output.Text);
        Assert.False(output.Fires);
        Assert.Equal(7, output.Revision);
        MafContextValue context = Assert.Single(output.Context);
        Assert.Equal("上下文", context.Port.Value);
        Assert.Equal("内容", context.Text);
        Assert.Equal("来源", context.Source);
    }
}