using ErrorOr;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Host.Platform;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.FlowIntegration.HostInput.Tests;

/// <summary>宿主开始输入表的校验：表项与流程开始入口的一致性在任务提交时判定，流程编译不涉及这份配置。</summary>
public sealed class HostStartInputsTests
{
    private static readonly FlowName Name = new("默认");

    private static readonly PortName Target = new("目标");
    private static readonly PortName StartPath = new("启动路径");
    private static readonly PortName Model = new("模型");
    private static readonly PortName FixedPort = new("环境");
    private static readonly PortName DefaultedPort = new("分支");

    [Fact(DisplayName = "表单按端口给出宿主输入名，解析结果原样返回")]
    public void AFormMapsItsPortsToHostInputs()
    {
        HostStartInputs table = Table((StartPath, StartSources.Workspace), (Model, StartSources.Model));

        ErrorOr<IReadOnlyDictionary<PortName, string>> resolved = table.Resolve(Name, Ports());

        Assert.False(resolved.IsError);
        Assert.Equal(StartSources.Workspace, resolved.Value[StartPath]);
        Assert.Equal(StartSources.Model, resolved.Value[Model]);
    }

    [Fact(DisplayName = "没有表项的流程不获得宿主输入")]
    public void AFlowWithoutAFormGetsNoHostInput()
    {
        HostStartInputs table = Table((StartPath, StartSources.Workspace));
        FlowName other = new("另一条");

        Assert.Empty(table.Bindings(other));
        Assert.Empty(table.Resolve(other, Ports()).Value);
    }

    [Fact(DisplayName = "端口名与宿主输入名相同但不在表里时不发生绑定")]
    public void APortNamedAfterAHostInputIsNotBoundWithoutAForm()
    {
        HostStartPort named = new(new PortName(StartSources.Workspace), null, true);

        Assert.Empty(Table().Resolve(Name, Ports(named)).Value);
    }

    [Fact(DisplayName = "表单里的开始端口必须在开始入口声明")]
    public void AFormPortMustBeDeclared()
    {
        ErrorOr<IReadOnlyDictionary<PortName, string>> resolved =
            Table((new PortName("未声明"), StartSources.Workspace)).Resolve(Name, Ports());

        resolved.AssertErrorsContain(
            new ExpectedError(
                ErrorCodes.TaskStartInput,
                ErrorLocation.HostInputPort("默认", "未声明"),
                "流程 默认 的开始入口没有声明开始输入表里的端口 未声明。"));
    }

    [Fact(DisplayName = "带固定值的开始端口不能进表")]
    public void AConstantPortCannotEnterAForm()
    {
        ErrorOr<IReadOnlyDictionary<PortName, string>> resolved =
            Table((FixedPort, StartSources.Workspace)).Resolve(Name, Ports());

        resolved.AssertErrorsContain(
            new ExpectedError(
                ErrorCodes.TaskStartInput,
                ErrorLocation.HostInputPort("默认", "环境"),
                "流程 默认 的开始端口 环境 带固定值，不能由宿主给值。"));
    }

    [Fact(DisplayName = "带默认值的开始端口可以进表，进表后由宿主给值")]
    public void ADefaultedPortMayEnterAForm()
    {
        ErrorOr<IReadOnlyDictionary<PortName, string>> resolved =
            Table((DefaultedPort, StartSources.Workspace)).Resolve(Name, Ports());

        Assert.False(resolved.IsError);
        Assert.Equal(StartSources.Workspace, resolved.Value[DefaultedPort]);
    }

    [Fact(DisplayName = "非 Text 开始端口不承载宿主给出的文本，进表时报错")]
    public void ANonTextPortCannotEnterAForm()
    {
        PortName trigger = new("触发");
        ErrorOr<IReadOnlyDictionary<PortName, string>> resolved =
            Table((trigger, StartSources.Workspace))
                .Resolve(Name, Ports(new HostStartPort(trigger, null, CarriesText: false)));

        resolved.AssertErrorsContain(
            new ExpectedError(
                ErrorCodes.TaskStartInput,
                ErrorLocation.HostInputPort("默认", "触发"),
                "流程 默认 的开始端口 触发 不是 Text 端口，不能由宿主给值。"));
    }

    [Fact(DisplayName = "表单给出的宿主输入名必须受支持")]
    public void AFormInputMustBeSupported()
    {
        ErrorOr<IReadOnlyDictionary<PortName, string>> resolved =
            Table((StartPath, "NOT_AN_INPUT")).Resolve(Name, Ports());

        resolved.AssertErrorsContain(
            new ExpectedError(
                ErrorCodes.TaskStartInput,
                ErrorLocation.HostInputPort("默认", "启动路径"),
                "流程 默认 的开始端口 启动路径 引用了不受支持的宿主输入 NOT_AN_INPUT。"));
    }

    [Fact(DisplayName = "表项的错误一次给全")]
    public void EveryInconsistentEntryIsReported()
    {
        ErrorOr<IReadOnlyDictionary<PortName, string>> resolved = Table(
            (new PortName("未声明"), StartSources.Workspace),
            (FixedPort, StartSources.Task),
            (Model, "NOT_AN_INPUT")).Resolve(Name, Ports());

        resolved.AssertErrorsContain(
            new ExpectedError(
                ErrorCodes.TaskStartInput,
                ErrorLocation.HostInputPort("默认", "未声明"),
                "流程 默认 的开始入口没有声明开始输入表里的端口 未声明。"));
        resolved.AssertErrorsContain(
            new ExpectedError(
                ErrorCodes.TaskStartInput,
                ErrorLocation.HostInputPort("默认", "环境"),
                "流程 默认 的开始端口 环境 带固定值，不能由宿主给值。"));
        resolved.AssertErrorsContain(
            new ExpectedError(
                ErrorCodes.TaskStartInput,
                ErrorLocation.HostInputPort("默认", "模型"),
                "流程 默认 的开始端口 模型 引用了不受支持的宿主输入 NOT_AN_INPUT。"));
    }

    [Fact(DisplayName = "表里的流程名不是合法流程名时在建立输入表时报错")]
    public void AnInvalidFlowNameIsRejectedWhileCreatingTheTable()
    {
        ErrorOr<HostStartInputs> created = HostStartInputs.Create(
            new Dictionary<string, IReadOnlyDictionary<string, string>> { ["  "] = new Dictionary<string, string>() },
            StartSources.Supported);

        created.AssertErrorCodeAt(ErrorCodes.TaskStartInput, ErrorLocation.HostInputFile());
    }

    private static HostStartInputs Table(params (PortName Port, string Input)[] entries) =>
        new(new Dictionary<FlowName, IReadOnlyDictionary<PortName, string>>
        {
            [Name] = entries.ToDictionary(entry => entry.Port, entry => entry.Input),
        }, StartSources.Supported);

    /// <summary>一条名为默认的流程：目标与启动路径是普通开始端口，环境带固定值，分支带默认值。</summary>
    private static IReadOnlyList<HostStartPort> Ports(params HostStartPort[] extra) =>
        [
            new HostStartPort(Target, null, true),
            new HostStartPort(StartPath, null, true),
            new HostStartPort(Model, null, true),
            new HostStartPort(FixedPort, "固定", true),
            new HostStartPort(DefaultedPort, null, true),
            .. extra,
        ];
}
