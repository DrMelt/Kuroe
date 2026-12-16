using ErrorOr;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Node.File.Tests;

/// <summary>文件节点类型的形状与类型规则：派发执行，按版本读写工作目录内文件。</summary>
public sealed class FileNodeTypeTests
{
    private const string FlowName = "测试";
    private const string ReadLabel = "读入";
    private const string WriteLabel = "写出";

    private static readonly FileExecutionParameters Parameters = new()
    {
        Path = "{root}/a.txt",
        Variables = new Dictionary<string, string> { ["root"] = "任务路径" },
        RootDirectory = Path.GetFullPath("."),
        MaxChars = 8000,
    };

    private static readonly FileReadNodeType ReadType = new(Parameters);
    private static readonly FileWriteNodeType WriteType = new(Parameters);

    [Fact(DisplayName = "文件节点名称是文件书写的种类")]
    public void NamesAreTheKindsWrittenInFiles()
    {
        Assert.Equal("FileRead", FileReadNodeTypes.Name.Value);
        Assert.Equal("FileWrite", FileWriteNodeTypes.Name.Value);
        Assert.Equal(FileReadNodeTypes.Name, ReadType.Kind);
        Assert.Equal(FileWriteNodeTypes.Name, WriteType.Kind);
    }

    [Fact(DisplayName = "文件类型创建把声明保留在实例上")]
    public void CreateKeepsTheDeclarationOnTheInstance()
    {
        INodeType read = FileReadNodeTypes.Create(Parameters);
        INodeType write = FileWriteNodeTypes.Create(Parameters);

        Assert.Same(Parameters, Assert.IsType<FileReadNodeType>(read).Parameters);
        Assert.Same(Parameters, Assert.IsType<FileWriteNodeType>(write).Parameters);
    }

    [Fact(DisplayName = "读取默认八千字符写入默认无上限")]
    public void DefaultLimitsAre8000ForReadAndUnlimitedForWrite()
    {
        Assert.Equal(8000, FileReadNodeTypes.DefaultMaxChars);
        Assert.Equal(0, FileWriteNodeTypes.DefaultMaxChars);
    }

    [Fact(DisplayName = "读取形状接受文本与信号输入并产出文本")]
    public void ReadShapeTakesTextAndSignalInputsAndProducesText()
    {
        NodeTypeShape shape = ReadType.Shape;

        Assert.True(shape.DispatchesExecutions);
        Assert.False(shape.Organizes);
        Assert.False(shape.StartsUnaided);
        Assert.Equal([PortTypes.Text, PortTypes.Signal], shape.InputTypes);
        Assert.Equal([PortTypes.Text], shape.OutputTypes);
    }

    [Fact(DisplayName = "写入形状接受文本与信号输入并可产出文本或信号")]
    public void WriteShapeTakesTextAndSignalInputsAndMayProduceTextOrSignal()
    {
        NodeTypeShape shape = WriteType.Shape;

        Assert.True(shape.DispatchesExecutions);
        Assert.False(shape.Organizes);
        Assert.False(shape.StartsUnaided);
        Assert.Equal([PortTypes.Text, PortTypes.Signal], shape.InputTypes);
        Assert.Equal([PortTypes.Text, PortTypes.Signal], shape.OutputTypes);
    }

    [Fact(DisplayName = "普通读取节点通过")]
    public void PlainReadNodePasses() => Assert.Empty(Failures(ReadType, ReadLabel, ReadNode()));

    [Fact(DisplayName = "普通写入节点通过")]
    public void PlainWriteNodePasses() => Assert.Empty(Failures(WriteType, WriteLabel, WriteNode()));

    [Fact(DisplayName = "读取拒绝非正的执行上限")]
    public void ReadRejectsNonPositiveMaxExecutions()
    {
        NodeSpec node = ReadNode() with
        {
            Spec = new ExecutableSpec { MaxExecutions = 0 },
        };

        AssertErrors(
            Failures(ReadType, ReadLabel, node),
            ExpectedError.Node(FlowName, ReadLabel, "MaxExecutions 必须是正整数。"));
    }

    [Fact(DisplayName = "写入拒绝非正的执行上限")]
    public void WriteRejectsNonPositiveMaxExecutions()
    {
        NodeSpec node = WriteNode() with
        {
            Spec = new ExecutableSpec { MaxExecutions = 0 },
        };

        AssertErrors(
            Failures(WriteType, WriteLabel, node),
            ExpectedError.Node(FlowName, WriteLabel, "MaxExecutions 必须是正整数。"));
    }

    [Fact(DisplayName = "读取要求一个触发输入与恰好一个输出")]
    public void ReadRequiresOneTriggerInputAndExactlyOneOutput()
    {
        IReadOnlyList<Error> errors = Failures(ReadType, ReadLabel, ReadNode() with { Inputs = [], Outputs = [] });

        AssertErrorsContain(
            errors,
            ExpectedError.Node(FlowName, ReadLabel, "文件读取节点必须声明至少一个 Signal 输入端口作为触发。"));
        AssertErrorsContain(
            errors,
            ExpectedError.Node(FlowName, ReadLabel, "路径变量 root 映射到未声明的输入端口 任务路径。"));
        AssertErrorsContain(
            errors,
            ExpectedError.Node(FlowName, ReadLabel, "文件读取节点必须声明一个输出端口，读取内容写入该端口。"));
    }

    [Fact(DisplayName = "读取拒绝路径变量之外的文本输入")]
    public void ReadRejectsTextInputsOutsidePathVariables()
    {
        InputPort[] inputs =
        [
            new(new PortName("任务路径"), PortTypes.Text),
            new(new PortName("触发"), PortTypes.Signal),
            new(new PortName("正文"), PortTypes.Text),
        ];

        AssertErrorsContain(
            Failures(ReadType, ReadLabel, ReadNode(inputs)),
            ExpectedError.Node(FlowName, ReadLabel, "文件读取节点的 Text 输入必须是路径变量端口。"));
    }

    [Fact(DisplayName = "读取拒绝信号变量端口")]
    public void ReadRejectsASignalVariablePort()
    {
        InputPort[] inputs =
        [
            new(new PortName("任务路径"), PortTypes.Signal),
            new(new PortName("触发"), PortTypes.Signal),
        ];

        AssertErrorsContain(
            Failures(ReadType, ReadLabel, ReadNode(inputs)),
            ExpectedError.Node(FlowName, ReadLabel, "路径变量 root 映射到的输入端口 任务路径 必须是 Text。"));
    }

    [Fact(DisplayName = "读取拒绝多于一个输出")]
    public void ReadRejectsMoreThanOneOutput()
    {
        Port[] outputs =
        [
            new(new PortName("一"), PortTypes.Text),
            new(new PortName("二"), PortTypes.Text),
        ];

        AssertErrorsContain(
            Failures(ReadType, ReadLabel, ReadNode(outputs: outputs)),
            ExpectedError.Node(FlowName, ReadLabel, "文件读取节点必须声明一个输出端口，读取内容写入该端口。"));
    }

    [Fact(DisplayName = "写入要求恰好一个文本输入")]
    public void WriteRequiresExactlyOneTextInput()
    {
        InputPort[] inputs =
        [
            new(new PortName("正文"), PortTypes.Text),
            new(new PortName("补充"), PortTypes.Text),
            new(new PortName("任务路径"), PortTypes.Text),
        ];

        AssertErrorsContain(
            Failures(WriteType, WriteLabel, WriteNode(inputs)),
            ExpectedError.Node(FlowName, WriteLabel, "文件写入节点必须声明一个 Text 输入端口，写入内容取自它。"));
    }

    [Fact(DisplayName = "写入要求变量端口")]
    public void WriteRequiresTheVariablePort()
    {
        InputPort[] inputs = [new(new PortName("正文"), PortTypes.Text)];

        AssertErrorsContain(
            Failures(WriteType, WriteLabel, WriteNode(inputs)),
            ExpectedError.Node(FlowName, WriteLabel, "路径变量 root 映射到未声明的输入端口 任务路径。"));
    }

    [Fact(DisplayName = "写入接受文本输入旁的信号输入")]
    public void WriteAcceptsSignalInputsAlongsideTheTextInput()
    {
        InputPort[] inputs =
        [
            new(new PortName("正文"), PortTypes.Text),
            new(new PortName("任务路径"), PortTypes.Text),
            new(new PortName("批准"), PortTypes.Signal),
        ];

        Assert.Empty(Failures(WriteType, WriteLabel, WriteNode(inputs)));
    }

    [Fact(DisplayName = "写入拒绝多于一个输出")]
    public void WriteRejectsMoreThanOneOutput()
    {
        Port[] outputs =
        [
            new(new PortName("一"), PortTypes.Text),
            new(new PortName("二"), PortTypes.Signal),
        ];

        AssertErrorsContain(
            Failures(WriteType, WriteLabel, WriteNode(outputs: outputs)),
            ExpectedError.Node(FlowName, WriteLabel, "文件写入节点最多声明一个输出端口。"));
    }

    [Fact(DisplayName = "文件节点执行上限必须为正")]
    public void MaxExecutionsMustBePositive()
    {
        NodeSpec read = ReadNode() with { Spec = new ExecutableSpec { MaxExecutions = 0 } };
        NodeSpec write = WriteNode() with { Spec = new ExecutableSpec { MaxExecutions = 0 } };

        AssertErrorsContain(
            Failures(ReadType, ReadLabel, read),
            ExpectedError.Node(FlowName, ReadLabel, "MaxExecutions 必须是正整数。"));
        AssertErrorsContain(
            Failures(WriteType, WriteLabel, write),
            ExpectedError.Node(FlowName, WriteLabel, "MaxExecutions 必须是正整数。"));
    }

    private static IReadOnlyList<Error> Failures(INodeType type, string label, NodeSpec node)
    {
        NodeValidationErrors errors = NodeValidationErrors.Flow(FlowName, label);
        type.Validate(node, errors.Scope, errors.Add);

        return errors.Errors;
    }

    private static NodeSpec ReadNode(InputPort[]? inputs = null, Port[]? outputs = null) => new()
    {
        Label = new NodeLabel(ReadLabel),
        Type = ReadType,
        Spec = new ExecutableSpec(),
        Inputs = inputs
            ?? [
                new InputPort(new PortName("任务路径"), PortTypes.Text),
                new InputPort(new PortName("触发"), PortTypes.Signal),
            ],
        Outputs = outputs ?? [new Port(new PortName("正文"), PortTypes.Text)],
    };

    private static NodeSpec WriteNode(InputPort[]? inputs = null, Port[]? outputs = null) => new()
    {
        Label = new NodeLabel(WriteLabel),
        Type = WriteType,
        Spec = new ExecutableSpec(),
        Inputs = inputs
            ?? [
                new InputPort(new PortName("正文"), PortTypes.Text),
                new InputPort(new PortName("任务路径"), PortTypes.Text),
            ],
        Outputs = outputs ?? [],
    };
}
