using ErrorOr;

namespace Kuroe.EventGateway.Hosting;

/// <summary>启动与收口期的写出口约定：告警、错误与恢复失败一律写 stderr，不与事件流响应争用标准输出。</summary>
internal interface IGatewayOutput
{
    /// <summary>按错误码与说明写出全部错误。</summary>
    void Report(IEnumerable<Error> errors);

    /// <summary>写出不阻断启动的提示。</summary>
    void Hint(IEnumerable<Error> warnings);
}
