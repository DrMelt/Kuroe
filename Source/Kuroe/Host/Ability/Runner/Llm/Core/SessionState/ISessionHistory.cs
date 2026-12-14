using ApiHub.Shared.Models;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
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

    /// <summary>本轮可用的工具路径，没有能力时为空集合。</summary>
    IReadOnlyList<ToolPath> ToolPaths { get; }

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

    /// <summary>该执行的能力面：声明的白名单与按输出端口附上的契约能力。</summary>
    public IReadOnlyList<ToolPath> ToolPaths => ExecutionToolPaths.For(parameters.Tools, request.OutputPorts);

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
                    .Select(value => new ChatMessage(ChatRole.User, Text(port, description, value.Text))));
            }
        }
    }

    /// <summary>一条输入消息：有端口说明时置于内容之前，内容保持原文。</summary>
    private static string Text(ExecutionPortName port, string? description, string text) =>
        string.IsNullOrWhiteSpace(description)
            ? text
            : $"输入端口「{port.Value}」：{description.ReplaceLineEndings(" ").Trim()}\n{text}";
}
