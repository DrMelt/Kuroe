using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.Arguments;
using Kuroe.Host.Ability.Tool.Surface.Contract.Paths;
using Kuroe.Host.Ability.Tool.Surface.Contract.Records;
using Kuroe.Host.Ability.Tool.Surface.Contract.Results;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tools;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Microsoft.Extensions.AI;

namespace Kuroe.Host.Ability.Runner.Llm.Tools;

/// <summary>一次执行可调用的函数集合，外加记录调用的包装。
/// 集合属于一次执行，不再按请求重新绑定。
/// 工具面按白名单给出：只给路径落在名单里的函数及其子树。JSON 承载由 <see cref="IToolJson"/> 给出。</summary>
public sealed class ToolCollection
{
    private readonly ToolFunction[] _functions;
    private readonly IToolJson _json;

    /// <summary>收集各工具源的函数。</summary>
    public ToolCollection(IEnumerable<ToolFunction> functions, IToolJson json)
    {
        _functions = [.. functions];
        _json = json;
        Definitions = [.. _functions.Select(function => function.Definition)];
        Names = [.. Definitions.Select(definition => definition.Path.Name)];
    }

    /// <summary>按定义建立只供展示的集合，不建立任何工具函数。</summary>
    public static ToolCollection ForDisplay(IEnumerable<ToolDefinition> definitions, IToolJson json) =>
        new([.. definitions], json);

    private ToolCollection(IReadOnlyList<ToolDefinition> definitions, IToolJson json)
    {
        _functions = [];
        _json = json;
        Definitions = definitions;
        Names = [.. Definitions.Select(definition => definition.Path.Name)];
    }

    /// <summary>全部函数的定义，按声明顺序排列。</summary>
    public IReadOnlyList<ToolDefinition> Definitions { get; }

    /// <summary>函数名，取工具路径的末段。</summary>
    public IReadOnlyList<ToolName> Names { get; }

    /// <summary>模型可调用的工具函数，请求选项与工具执行共用这一份。没有声明时为空。
    /// 工具面按本轮的能力路径给出：只给路径落在名单里的函数及其子树。每次调用按时间源记录耗时。</summary>
    internal IReadOnlyList<AIFunction> Build(
        IExecutionRequestEntry requests,
        IReadOnlyList<ToolPath> tools,
        TimeProvider time)
    {
        List<AIFunction> result = [];
        foreach (ToolFunction function in _functions)
        {
            if (tools.Any(entry => entry.Allows(function.Definition.Path.Value)))
            {
                result.Add(new DeclaredFunction(function, requests, _json, time));
            }
        }

        return result;
    }

    /// <summary>按声明执行的函数，调用参数与结果写进过程记录，过程条目随后播发。
    /// 模型侧的名字取路径的调用名，过程记录与展示仍用路径。交回模型的是统一 JSON envelope。</summary>
    private sealed class DeclaredFunction(
        ToolFunction declaration,
        IExecutionRequestEntry requests,
        IToolJson json,
        TimeProvider time) : AIFunction
    {
        public override string Name => declaration.Definition.Path.CallName.Value;

        public override string Description => declaration.Definition.Description;

        public override JsonElement JsonSchema => declaration.Definition.InputSchema.Json;

        public override JsonElement? ReturnJsonSchema => declaration.Definition.ReturnSchema.Json;

        protected override ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
        {
            string parameters = json.Describe(arguments);
            requests.ReportProgress($"调用工具 {declaration.Definition.Path.Value}");
            long started = time.GetTimestamp();
            try
            {
                ErrorOr<ToolPayload> outcome;
                try
                {
                    outcome = declaration.Invoke(new ToolCallArguments(arguments));
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    Record(new ToolCallRecord(
                        declaration.Definition.Path.Value,
                        parameters,
                        $"{ex.GetType().Name}: {ex.Message}",
                        true));

                    throw;
                }

                TimeSpan elapsed = time.GetElapsedTime(started);
                string result = ToolResult.Render(outcome, elapsed);
                Record(new ToolCallRecord(
                    declaration.Definition.Path.Value,
                    parameters,
                    result,
                    outcome.IsError));

                return new ValueTask<object?>(result);
            }
            finally
            {
                requests.ReportProgress(string.Empty);
            }
        }

        /// <summary>一次调用写入执行记录。</summary>
        private void Record(ToolCallRecord call)
        {
            string invocation = call.Arguments.Length == 0
                ? call.Name
                : $"{call.Name} {call.Arguments}";
            string text = call.Outcome.Length == 0
                ? invocation
                : $"{invocation}\n{call.Outcome}";
            requests.AppendEntry(
                LlmRecordFormats.Tool,
                "工具",
                text,
                string.Empty,
                call.Failed ? ProcessRecordLevel.Warning : ProcessRecordLevel.Information);
        }
    }
}
