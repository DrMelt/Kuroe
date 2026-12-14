namespace Kuroe.Kernel.Execution.Contract.PortContract;

/// <summary>一次执行的端口访问：本次可读的端口文本与输出端口声明。工具按它读取运行期环境，不接触执行请求的具体形状。</summary>
public interface IExecutionPortAccess
{
    /// <summary>本次执行的输出端口声明。</summary>
    IReadOnlyList<ExecutionOutputPort> Outputs { get; }

    /// <summary>某个输入端口的文本，未装配时为空。</summary>
    string? Text(ExecutionPortName port);
}