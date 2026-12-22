using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.FlowDescription.Definition.Contract.Tests.Node;

/// <summary>输出端口声明：允许的输出类型由声明方式决定。</summary>
public sealed class OutputDeclarationTests
{
    [Fact(DisplayName = "声明输出使用声明的类型范围")]
    public void DeclaredUsesTheDeclaredTypeRange()
    {
        NodeTypeShape shape = new() { OutputTypes = [PortTypes.Text] };

        Assert.IsType<OutputDeclaration.Declared>(shape.Outputs);
        Assert.Equal([PortTypes.Text], shape.AllowedOutputTypes);
    }

    [Fact(DisplayName = "派生输出使用声明的类型范围")]
    public void DerivedOutputsUseTheDeclaredTypeRange()
    {
        NodeTypeShape shape = new()
        {
            Outputs = OutputDeclaration.DerivedFromInputs.Instance,
            OutputTypes = [PortTypes.Text, PortTypes.Signal],
        };

        Assert.Equal([PortTypes.Text, PortTypes.Signal], shape.AllowedOutputTypes);
    }

    [Fact(DisplayName = "给定输出使用端口类型")]
    public void GivenOutputsUseThePortTypes()
    {
        NodeTypeShape shape = new()
        {
            Outputs = new OutputDeclaration.Given(
            [
                new Port(new PortName("Output"), PortTypes.Text),
                new Port(new PortName("Completed"), PortTypes.Signal),
            ]),
        };

        Assert.Equal([PortTypes.Text, PortTypes.Signal], shape.AllowedOutputTypes);
    }
}
