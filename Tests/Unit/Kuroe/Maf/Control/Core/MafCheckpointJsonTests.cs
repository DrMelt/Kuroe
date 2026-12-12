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
            typeof(MafInstanceId),
            typeof(MafInstanceId[]),
            typeof(MafNodeId),
            typeof(PublicationRevision),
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
        MafNodeId source = new("来源");
        MafStepMessage message = new(
            source,
            [
                new MafStepOutput(source, new PortName("输出"), "文本")
                {
                    Fires = false,
                    Context = [new MafContextValue(new PortName("上下文"), "内容", "来源")],
                    Revision = new PublicationRevision(7),
                },
            ])
        {
            Revision = new PublicationRevision(7),
        };
        JsonTypeInfo<MafStepMessage> info = MafCheckpointJson.Default.MafStepMessage;

        string json = JsonSerializer.Serialize(message, info);
        MafStepMessage? roundTripped = JsonSerializer.Deserialize(json, info);

        Assert.NotNull(roundTripped);
        Assert.Equal(message.Step, roundTripped.Step);
        Assert.Equal(message.Revision, roundTripped.Revision);
        MafStepOutput output = Assert.Single(roundTripped.Outputs);
        Assert.Equal(source, output.Step);
        Assert.Equal("输出", output.Port.Value);
        Assert.Equal("文本", output.Text);
        Assert.False(output.Fires);
        Assert.Equal(new PublicationRevision(7), output.Revision);
        MafContextValue context = Assert.Single(output.Context);
        Assert.Equal("上下文", context.Port.Value);
        Assert.Equal("内容", context.Text);
        Assert.Equal("来源", context.Source);
    }

    [Fact(DisplayName = "检查点上下文往返实例标识")]
    public void Context_round_trips_instance_id()
    {
        MafNodeId parent = new("父容器");
        MafNodeId child = new("子容器");
        MafInstanceId instance = MafInstanceId.Root
            .Child(parent, new PublicationRevision(1))
            .Child(child, new PublicationRevision(2));
        JsonSerializerOptions options = MafCheckpointJson.Default.Options;

        string json = JsonSerializer.Serialize(instance, options);
        MafInstanceId? roundTripped = JsonSerializer.Deserialize<MafInstanceId>(json, options);

        Assert.NotNull(roundTripped);
        Assert.Equal(instance.Key, roundTripped.Key);
        Assert.Equal(instance.Container, roundTripped.Container);
        Assert.Equal(instance.Version, roundTripped.Version);
    }

    [Fact(DisplayName = "检查点写侧选项保留非 ASCII 字符")]
    public void Write_options_keep_non_ascii_characters()
    {
        MafNodeId source = new("来源");
        MafStepMessage message = new(
            source,
            [new MafStepOutput(source, new PortName("输出"), "文本")]);
        JsonTypeInfo<MafStepMessage> info =
            (JsonTypeInfo<MafStepMessage>)MafCheckpointJson.WriteOptions.GetTypeInfo(typeof(MafStepMessage));

        string json = JsonSerializer.Serialize(message, info);

        Assert.Contains("文本", json);
        Assert.DoesNotContain("\\u", json);
    }
}