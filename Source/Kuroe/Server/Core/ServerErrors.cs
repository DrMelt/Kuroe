using ErrorOr;
using Kuroe.Application.Contract;

namespace Kuroe.Server;

/// <summary>网络接口的错误构造：传输层校验错误与请求处理中的未预期错误。</summary>
internal static class ServerErrors
{
    /// <summary>任务号格式不合法。</summary>
    public static Error InvalidTaskId() => Error.Validation(FlowErrorCodes.TaskNotFound, "任务号不存在。");

    /// <summary>执行号格式不合法。</summary>
    public static Error InvalidExecutionId() => Error.Validation(FlowErrorCodes.ExecutionNotFound, "执行号不存在。");

    /// <summary>流程名或实现没有对应模板。</summary>
    public static Error FlowNotFound(string name) => Error.Validation(FlowErrorCodes.FlowNotFound, $"流程 {name} 不存在。");

    /// <summary>请求内容不合法。</summary>
    public static Error InvalidRequest(string message) => Error.Validation(FlowErrorCodes.RequestInvalid, message);

    /// <summary>请求体缺少字符串字段或字段不是字符串。</summary>
    public static Error MissingField(string name) => InvalidRequest($"请求体需要字符串字段 {name}。");

    /// <summary>请求体可选字段不是字符串。</summary>
    public static Error InvalidField(string name) => InvalidRequest($"请求体字段 {name} 必须是字符串。");

    /// <summary>开始输入的值不是字符串。</summary>
    public static Error InvalidStartInput(string port) => InvalidRequest($"字段 inputs.{port} 必须是字符串。");

    /// <summary>开始输入表不是对象。</summary>
    public static Error InvalidStartInputs() => InvalidRequest("字段 inputs 必须是对象。");

    /// <summary>请求体必须是 JSON 对象。</summary>
    public static Error BodyNotObject() => InvalidRequest("请求体必须是 JSON 对象。");

    /// <summary>缺少查询参数。</summary>
    public static Error MissingQuery(string name) => InvalidRequest($"缺少查询参数 {name}。");

    /// <summary>请求处理中的未预期错误。</summary>
    public static Error Internal() => Error.Unexpected(ServerErrorCodes.Internal, "请求处理失败。");

    /// <summary>启动或收口期的未预期错误，写 stderr 时带上异常说明。</summary>
    public static Error Internal(string message) => Error.Unexpected(ServerErrorCodes.Internal, message);
}
