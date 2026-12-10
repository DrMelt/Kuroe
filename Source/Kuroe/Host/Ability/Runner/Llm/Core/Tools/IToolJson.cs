using Microsoft.Extensions.AI;

namespace Kuroe.Host.Ability.Runner.Llm.Tools;

/// <summary>工具函数的 JSON 承载：一次调用的实参文本。实现由本节点配套的 Json 项目给出，
/// 由宿主在装配处注册。</summary>
public interface IToolJson
{
    /// <summary>一次调用的实参写成 JSON 文本。</summary>
    string Describe(AIFunctionArguments arguments);
}
