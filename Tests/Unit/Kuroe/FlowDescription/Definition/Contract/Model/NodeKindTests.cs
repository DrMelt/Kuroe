using Kuroe.FlowDescription.Definition.Contract.Model;
using Xunit;

namespace Kuroe.FlowDescription.Definition.Contract.Tests.Model;

/// <summary>节点类型名：身份由类型名文本给出，文本即流程文件里写的 Kind 取值。</summary>
public sealed class NodeKindTests
{
    [Fact(DisplayName = "文本种类以值形式呈现")]
    public void TextFormIsTheValue() =>
        Assert.Equal("Input", new NodeKind("Input").ToString());
}
