using ErrorOr;

namespace Kuroe.EventGateway.Hosting;

/// <summary>启动与收口期的写出口：告警、错误与恢复失败一律写 stderr，不与事件流响应争用标准输出。</summary>
internal sealed class GatewayOutput(TextWriter error) : IGatewayOutput
{
    /// <summary>按错误码与说明写出全部错误。</summary>
    public void Report(IEnumerable<Error> errors)
    {
        foreach (Error failure in errors)
        {
            error.WriteLine($"错误：{failure.Code}：{failure.Description}");
        }
    }

    /// <summary>写出不阻断启动的提示。</summary>
    public void Hint(IEnumerable<Error> warnings)
    {
        foreach (Error warning in warnings)
        {
            error.WriteLine(warning.Description);
        }
    }
}
