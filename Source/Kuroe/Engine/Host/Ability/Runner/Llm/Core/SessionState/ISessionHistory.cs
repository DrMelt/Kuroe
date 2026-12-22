using ApiHub.Contract.Models;
using Kuroe.Host.Ability.Runner.Llm.Conversation;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;
using Microsoft.Extensions.AI;

namespace Kuroe.Host.Ability.Runner.Llm.SessionState;

/// <summary>会话历史的来源：决定用哪个模型、本轮请求的模型侧内容与历史起点。</summary>
internal interface ISessionHistory
{
    /// <summary>本轮使用的模型，未选择时为空。</summary>
    ModelName? Model { get; }

    /// <summary>本轮系统指令，没有内容时为空。</summary>
    string? SystemPrompt { get; }

    /// <summary>把本轮输入追加到历史。</summary>
    void LayOut(List<ChatMessage> messages);
}

/// <summary>一次执行的会话：历史起点由执行的输入端口给出，执行期间来源不再改变。</summary>
internal sealed class ExecutionHistory(ExecutionRequest request, LlmExecutionParameters parameters) : ISessionHistory
{
    public ModelName? Model =>
        parameters.Model is { Length: > 0 } model && ModelName.Create(model) is { IsError: false } parsed
            ? parsed.Value
            : null;

    /// <summary>该执行的系统指令：声明的恒定块，置于请求最前。</summary>
    public string? SystemPrompt => parameters.SystemPromptText();

    public void LayOut(List<ChatMessage> messages)
    {
        IReadOnlyDictionary<ExecutionPortName, string> descriptions = request.InputPorts
            .Where(port => !string.IsNullOrWhiteSpace(port.Description))
            .ToDictionary(port => port.Name, port => port.Description!);

        Add(parameters.ContextInputs);
        Add(parameters.PromptInputs);

        void Add(IReadOnlyList<ExecutionPortName> ports)
        {
            foreach (ExecutionPortName port in ports)
            {
                string? description = descriptions.GetValueOrDefault(port);
                messages.AddRange(request.Inputs
                    .Where(value => value.Port == port && value.Text.Length > 0)
                    .Select(value => LlmMessageOriginMetadata.Mark(
                        new ChatMessage(
                            ChatRole.User,
                            LlmInputMessage.Text(port, description, value.Text)),
                        LlmMessageOrigin.Input)));
            }
        }
    }

}
