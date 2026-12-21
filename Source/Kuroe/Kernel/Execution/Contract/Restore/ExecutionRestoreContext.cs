using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Kernel.Execution.Contract.Restore;

/// <summary>建立恢复计划时交给执行实现的输入：本次执行的标识、请求、装配结果、恢复负载与本轮契约。</summary>
public sealed record ExecutionRestoreContext(
    ExecutionId Execution,
    ExecutionRequest Request,
    ExecutionInvocation Invocation,
    ExecutionPayload Payload,
    ExecutionContract Contract);
