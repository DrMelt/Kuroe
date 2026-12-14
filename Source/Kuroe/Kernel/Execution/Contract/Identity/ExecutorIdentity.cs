namespace Kuroe.Kernel.Execution.Contract.Identity;

/// <summary>执行器身份：本次执行由哪一种执行器完成。由提供执行器绑定的执行器项目给出，执行核心只透传与比对。</summary>
public readonly record struct ExecutorIdentity(string Value)
{
    /// <summary>执行器身份的文本形式。</summary>
    public override string ToString() => Value;
}