namespace Kuroe.Kernel.Execution.Contract.Identity;

/// <summary>声明自己由哪一种执行器完成的类型。节点类型以此给出步骤的执行器身份，执行器绑定使用同一身份。</summary>
public interface IExecutorIdentitySource
{
    /// <summary>本类型步骤的执行器身份。</summary>
    ExecutorIdentity Executor { get; }
}