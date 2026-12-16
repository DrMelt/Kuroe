namespace Kuroe.Host.Ability.Runner.Llm;

/// <summary>Llm 运行器的错误码。</summary>
public static class LlmErrorCodes
{
    /// <summary>模型请求失败。</summary>
    public const string Request = "Llm.Request";

    /// <summary>会话历史不可读。</summary>
    public const string Conversation = "Llm.Conversation";

    /// <summary>Llm 执行恢复准备或会话恢复失败。</summary>
    public const string Restore = "Llm.Restore";

    /// <summary>执行时会话种子属于其他模型或不可读。</summary>
    public const string Session = "Llm.Session";
}
