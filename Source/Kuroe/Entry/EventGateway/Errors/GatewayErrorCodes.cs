namespace Kuroe.EventGateway.Errors;

/// <summary>事件入口的错误码：配置、接收、收件箱与任务提交的诊断分类。</summary>
internal static class GatewayErrorCodes
{
    /// <summary>配置文件读取失败。</summary>
    public const string ConfigRead = "Event.ConfigRead";
    /// <summary>配置内容不是合法 JSON 或结构不符。</summary>
    public const string ConfigFormat = "Event.ConfigFormat";
    /// <summary>配置项不满足约束。</summary>
    public const string ConfigInvalid = "Event.ConfigInvalid";
    /// <summary>来源未配置。</summary>
    public const string SourceUnknown = "Event.SourceUnknown";
    /// <summary>签名校验失败。</summary>
    public const string Signature = "Event.Signature";
    /// <summary>缺少投递、事件或签名请求头。</summary>
    public const string HeaderMissing = "Event.HeaderMissing";
    /// <summary>投递标识不合法。</summary>
    public const string DeliveryInvalid = "Event.DeliveryInvalid";
    /// <summary>请求体不是合法 JSON。</summary>
    public const string PayloadInvalid = "Event.PayloadInvalid";
    /// <summary>请求体超过大小上限。</summary>
    public const string PayloadTooLarge = "Event.PayloadTooLarge";
    /// <summary>收件箱写入或读取失败。</summary>
    public const string Inbox = "Event.Inbox";
    /// <summary>密钥环境变量未设置或为空。</summary>
    public const string SecretMissing = "Event.SecretMissing";
    /// <summary>服务端地址不合法。</summary>
    public const string ServerAddressInvalid = "Event.ServerAddressInvalid";
    /// <summary>规则引用的载荷字段缺失或不是可取值。</summary>
    public const string RuleFieldMissing = "Event.RuleFieldMissing";
    /// <summary>规则引用的流程不存在。</summary>
    public const string FlowNotFound = "Event.FlowNotFound";
    /// <summary>未预期故障。</summary>
    public const string Internal = "Event.Internal";
}
