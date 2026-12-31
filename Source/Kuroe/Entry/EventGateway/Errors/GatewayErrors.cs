using ErrorOr;

namespace Kuroe.EventGateway.Errors;

/// <summary>事件入口的错误构造集中入口：配置、接收、收件箱与任务提交的诊断分类。</summary>
internal static class GatewayErrors
{
    /// <summary>配置读取失败。</summary>
    public static Error ConfigRead(string path, string detail) =>
        Error.Failure(GatewayErrorCodes.ConfigRead, $"读取事件配置 {path} 失败：{detail}");

    /// <summary>配置不是合法 JSON。</summary>
    public static Error ConfigFormat(string detail) =>
        Error.Validation(GatewayErrorCodes.ConfigFormat, $"事件配置格式不合法：{detail}");

    /// <summary>配置项不满足约束。</summary>
    public static Error ConfigInvalid(string detail) =>
        Error.Validation(GatewayErrorCodes.ConfigInvalid, detail);

    /// <summary>来源未配置。</summary>
    public static Error SourceUnknown(string source) =>
        Error.NotFound(GatewayErrorCodes.SourceUnknown, $"没有配置事件来源 {source}。");

    /// <summary>签名校验失败。</summary>
    public static Error SignatureInvalid() =>
        Error.Unauthorized(GatewayErrorCodes.Signature, "签名校验失败。");

    /// <summary>缺少请求头。</summary>
    public static Error HeaderMissing(string name) =>
        Error.Validation(GatewayErrorCodes.HeaderMissing, $"缺少请求头 {name}。");

    /// <summary>投递标识不合法。</summary>
    public static Error DeliveryInvalid(string detail) =>
        Error.Validation(GatewayErrorCodes.DeliveryInvalid, detail);

    /// <summary>请求体不是合法 JSON。</summary>
    public static Error PayloadInvalid() =>
        Error.Validation(GatewayErrorCodes.PayloadInvalid, "请求体不是合法 JSON 对象。");

    /// <summary>请求体超过大小上限。</summary>
    public static Error PayloadTooLarge(int limit) =>
        Error.Validation(GatewayErrorCodes.PayloadTooLarge, $"请求体超过 {limit} 字节上限。");

    /// <summary>收件箱写入或读取失败。</summary>
    public static Error InboxFailure(string detail) =>
        Error.Failure(GatewayErrorCodes.Inbox, $"事件收件箱操作失败：{detail}");

    /// <summary>密钥未设置。</summary>
    public static Error SecretMissing(string source, string environment) =>
        Error.Validation(GatewayErrorCodes.SecretMissing, $"来源 {source} 的密钥环境变量 {environment} 未设置或为空。");

    /// <summary>服务端地址不合法。</summary>
    public static Error ServerAddressInvalid(string address) =>
        Error.Validation(GatewayErrorCodes.ServerAddressInvalid, $"服务端地址不合法：{address}");

    /// <summary>规则引用的字段缺失。</summary>
    public static Error RuleFieldMissing(string rule, string path) =>
        Error.Validation(GatewayErrorCodes.RuleFieldMissing, $"规则 {rule} 引用的字段 {path} 缺失。");

    /// <summary>规则的流程不存在。</summary>
    public static Error FlowNotFound(string flow) =>
        Error.NotFound(GatewayErrorCodes.FlowNotFound, $"规则引用的流程 {flow} 不存在。");

    /// <summary>未预期故障。</summary>
    public static Error Internal() =>
        Error.Unexpected(GatewayErrorCodes.Internal, "请求处理失败。");
}
