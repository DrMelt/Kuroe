using Kuroe.FlowDescription.Definition.Contract.PortContract;

namespace Kuroe.FlowDescription.Compilation.Contract;

/// <summary>端口类型注册表：按名字解析端口类型，名字不区分大小写。内置类型固定，自定义类型经装配前注册确定，运行期只读。</summary>
public interface IPortTypeRegistry
{
    /// <summary>登记一个端口类型，声明默认模式与允许的模式集合。模式集合不能为空，默认模式必须在集合内。</summary>
    PortType Register(
        string name,
        PortSemantics semantics,
        PortMode defaultMode,
        params PortMode[] modes);

    /// <summary>按名字取端口类型，未注册时返回 false。</summary>
    bool TryParse(string? name, out PortType type);
}
