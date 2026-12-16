using ErrorOr;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.Ability.Node.Llm;

/// <summary>模型侧的错误构造。</summary>
public static class ModelErrors
{
    /// <summary>执行节点没有指定模型输入端口。</summary>
    public static Error ModelMissing(string node) =>
        Error.Validation(ModelErrorCodes.Node, $"节点 {node} 没有指定模型输入端口，无法确定使用的模型。");

    /// <summary>模型输入端口没有声明。</summary>
    public static Error ModelPortMissing(string node, PortName port) =>
        Error.Validation(ModelErrorCodes.Node, $"节点 {node} 没有声明模型输入端口 {port.Value}。");

    /// <summary>模型输入端口没有任务启动值。</summary>
    public static Error ModelNotProvided(string node, PortName port) =>
        Error.Validation(ModelErrorCodes.Node, $"节点 {node} 的模型输入端口 {port.Value} 没有任务启动值，无法确定使用的模型。");
}
