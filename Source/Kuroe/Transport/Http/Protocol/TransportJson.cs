using System.Text.Json;
using ErrorOr;
using Kuroe.Application.Model;

namespace Kuroe.Transport.Http.Protocol;

/// <summary>代码接口视图到 JSON 文本的写出：只做传输形状，不承载业务规则与展示文案。</summary>
public static class TransportJson
{
    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string Error(IReadOnlyList<Error> errors) =>
        Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteStartArray("errors");
            foreach (Error error in errors)
            {
                writer.WriteStartObject();
                writer.WriteString("code", error.Code);
                writer.WriteString("description", error.Description);
                writer.WriteString("type", error.Type.ToString());
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        });

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string Summary(StartupSummary summary) =>
        Write(writer =>
        {
            writer.WriteStartObject();
            WriteNullableString(writer, "model", summary.Model);
            writer.WriteNumber("providers", summary.Providers);
            writer.WriteNumber("models", summary.Models);
            writer.WriteNumber("flows", summary.Flows);
            writer.WriteNumber("tools", summary.Tools);
            writer.WriteEndObject();
        });

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string TaskList(IReadOnlyList<TaskSummary> tasks) =>
        Write(writer =>
        {
            writer.WriteStartArray();
            foreach (TaskSummary task in tasks)
            {
                WriteTaskSummary(writer, task);
            }

            writer.WriteEndArray();
        });

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string Task(TaskSnapshot task) => Write(writer => WriteTask(writer, task));

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string ExecutionList(IReadOnlyList<ExecutionSnapshot> executions) =>
        Write(writer =>
        {
            writer.WriteStartArray();
            foreach (ExecutionSnapshot execution in executions)
            {
                WriteExecution(writer, execution);
            }

            writer.WriteEndArray();
        });

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string Flows(IReadOnlyList<FlowTemplateView> flows) =>
        Write(writer =>
        {
            writer.WriteStartArray();
            foreach (FlowTemplateView flow in flows)
            {
                WriteFlowTemplate(writer, flow);
            }

            writer.WriteEndArray();
        });

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string Sessions(IReadOnlyList<SessionView> sessions) =>
        Write(writer =>
        {
            writer.WriteStartArray();
            foreach (SessionView session in sessions)
            {
                WriteSession(writer, session);
            }

            writer.WriteEndArray();
        });

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string Session(SessionView session) => Write(writer => WriteSession(writer, session));

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string SessionModes(IReadOnlyList<SessionModeView> modes) =>
        Write(writer =>
        {
            writer.WriteStartArray();
            foreach (SessionModeView mode in modes)
            {
                writer.WriteStartObject();
                writer.WriteString("key", mode.Key);
                writer.WriteString("label", mode.Label);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        });

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string History(DialogueHistoryView history) =>
        Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteStartArray("messages");
            foreach (DialogueMessageView message in history.Messages)
            {
                writer.WriteStartObject();
                writer.WriteBoolean("fromUser", message.FromUser);
                writer.WriteStartArray("parts");
                foreach (DialoguePartView part in message.Parts)
                {
                    writer.WriteStartObject();
                    switch (part)
                    {
                        case DialoguePartView.Text text:
                            writer.WriteString("kind", "text");
                            writer.WriteString("content", text.Content);
                            break;
                        case DialoguePartView.Reasoning reasoning:
                            writer.WriteString("kind", "reasoning");
                            writer.WriteString("content", reasoning.Content);
                            break;
                        case DialoguePartView.ToolCall call:
                            writer.WriteString("kind", "toolCall");
                            writer.WriteString("name", call.Name);
                            writer.WriteString("arguments", call.Arguments);
                            writer.WriteString("result", call.Result);
                            writer.WriteBoolean("failed", call.Failed);
                            break;
                        case DialoguePartView.ToolResult result:
                            writer.WriteString("kind", "toolResult");
                            writer.WriteString("content", result.Content);
                            writer.WriteBoolean("failed", result.Failed);
                            break;
                    }

                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteStartArray("tail");
            foreach (DialogueTailView tail in history.Tail)
            {
                writer.WriteStartObject();
                writer.WriteString("input", tail.Input);
                writer.WriteString("state", tail.State.ToString());
                WriteStrings(writer, "failures", tail.Failures);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            WriteErrors(writer, "errors", history.Errors);
            writer.WriteEndObject();
        });

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string Catalog(CatalogView catalog) =>
        Write(writer =>
        {
            writer.WriteStartObject();
            WriteNullableString(writer, "currentModel", catalog.CurrentModel);
            writer.WriteStartArray("providers");
            foreach (ProviderEntry provider in catalog.Providers)
            {
                writer.WriteStartObject();
                writer.WriteString("name", provider.Name);
                writer.WriteString("endpoint", provider.Endpoint);
                writer.WriteBoolean("credentialSet", provider.CredentialSet);
                writer.WriteBoolean("placeholderCredential", provider.PlaceholderCredential);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteStartArray("models");
            foreach (ModelEntry model in catalog.Models)
            {
                writer.WriteStartObject();
                writer.WriteString("name", model.Name);
                writer.WriteString("provider", model.Provider);
                writer.WriteString("providerModel", model.ProviderModel);
                writer.WriteBoolean("selected", model.Selected);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        });

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string Settings(
        string userLayerFile,
        IReadOnlyList<SettingSectionView> sections,
        Func<string, bool> editable) =>
        Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteString("userLayerFile", userLayerFile);
            writer.WriteStartArray("sections");
            foreach (SettingSectionView section in sections)
            {
                writer.WriteStartObject();
                writer.WriteString("name", section.Name);
                writer.WriteStartArray("entries");
                foreach (SettingEntryView entry in section.Entries)
                {
                    writer.WriteStartObject();
                    writer.WriteString("path", entry.Path);
                    writer.WriteString("name", entry.Name);
                    writer.WriteString("value", entry.Value);
                    writer.WriteBoolean("fromUserLayer", entry.FromUserLayer);
                    writer.WriteBoolean("editable", editable(entry.Path));
                    writer.WriteString("valueHint", entry.ValueHint);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        });

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string Tools(IReadOnlyList<ToolCatalogEntry> tools) =>
        Write(writer =>
        {
            writer.WriteStartArray();
            foreach (ToolCatalogEntry tool in tools)
            {
                writer.WriteStartObject();
                writer.WriteString("path", tool.Path);
                writer.WriteString("name", tool.Name);
                writer.WriteString("description", tool.Description);
                writer.WriteString("parameters", tool.Parameters);
                WriteNullableString(writer, "configuration", tool.Configuration);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        });

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string ToolPrefixes(IReadOnlyList<string> prefixes) =>
        Write(writer =>
        {
            writer.WriteStartArray();
            foreach (string prefix in prefixes)
            {
                writer.WriteStringValue(prefix);
            }

            writer.WriteEndArray();
        });

    private static void WriteTaskSummary(Utf8JsonWriter writer, TaskSummary task)
    {
        writer.WriteStartObject();
        writer.WriteString("id", task.Id.Value);
        writer.WriteString("title", task.Title);
        writer.WriteString("state", task.State.ToString());
        writer.WriteString("flow", task.FlowName);
        writer.WriteNumber("liveExecutions", task.LiveExecutions);
        writer.WriteNumber("progress", task.ProgressSteps);
        writer.WriteNumber("totalSteps", task.TotalSteps);
        writer.WriteNumber("pending", task.PendingCount);
        writer.WriteString("createdAt", task.CreatedAt);
        writer.WriteString("lastActivityAt", task.LastActivityAt);
        writer.WriteEndObject();
    }

    private static void WriteTask(Utf8JsonWriter writer, TaskSnapshot task)
    {
        writer.WriteStartObject();
        writer.WriteString("id", task.Id.Value);
        writer.WriteString("title", task.Title);
        writer.WriteString("state", task.State.ToString());
        writer.WriteString("flow", task.View.Name);
        writer.WriteNumber("liveExecutions", task.LiveExecutions);
        writer.WriteNumber("progress", task.ProgressSteps);
        writer.WriteNumber("totalSteps", task.TotalSteps);
        writer.WriteNumber("pending", task.Pending.Count);
        writer.WriteString("createdAt", task.CreatedAt);
        writer.WriteString("lastActivityAt", task.LastActivityAt);
        writer.WriteStartArray("inputs");
        foreach (StartInput input in task.Inputs.Values)
        {
            writer.WriteStartObject();
            writer.WriteString("port", input.Port.Value);
            writer.WriteString("text", input.Text);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        if (task.StartTexts is { } startTexts)
        {
            writer.WriteStartObject("startTexts");
            foreach ((PortName port, string text) in startTexts.Texts)
            {
                writer.WriteString(port.Value, text);
            }

            writer.WriteEndObject();
        }
        else
        {
            writer.WriteNull("startTexts");
        }

        writer.WriteStartArray("pendingSteps");
        foreach (PendingStepView pending in task.Pending)
        {
            writer.WriteStartObject();
            writer.WriteString("path", pending.Path);
            writer.WriteString("kind", pending.Kind.ToString());
            WriteNullableString(writer, "question", pending.Question);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteString("flowImplementation", task.View.Implementation.Value);
        writer.WriteStartObject("view");
        WriteFlowView(writer, task.View);
        writer.WriteEndObject();
        writer.WriteStartArray("executions");
        foreach (ExecutionSnapshot execution in task.Executions)
        {
            WriteExecution(writer, execution);
        }

        writer.WriteEndArray();
        writer.WriteStartArray("records");
        foreach (ProcessRecordEntry entry in task.RecordEntries)
        {
            writer.WriteStartObject();
            writer.WriteString("at", entry.At);
            writer.WriteString("level", entry.Level.ToString());
            writer.WriteString("format", entry.Format);
            writer.WriteString("label", entry.Label);
            writer.WriteString("text", entry.Text);
            writer.WriteString("payload", entry.Payload);
            WriteNullableNumber(writer, "execution", entry.Execution?.Value);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteExecution(Utf8JsonWriter writer, ExecutionSnapshot execution)
    {
        writer.WriteStartObject();
        writer.WriteNumber("id", execution.Id.Value);
        writer.WriteString("state", execution.State.ToString());
        writer.WriteString("step", execution.Request.Step.Value);
        writer.WriteString("executor", execution.Request.Executor.Value);
        writer.WriteString("owner", execution.Request.Owner.Value);
        writer.WriteString("progress", execution.Progress);
        writer.WriteString("createdAt", execution.CreatedAt);
        WriteNullableDateTime(writer, "startedAt", execution.StartedAt);
        WriteNullableDateTime(writer, "finishedAt", execution.FinishedAt);
        WriteNullableNumber(writer, "continuedFrom", execution.ContinuedFrom?.Value);
        writer.WriteNumber("requestCount", execution.Usage.RequestCount);
        writer.WriteNumber("requestsWithoutUsage", execution.Usage.RequestsWithoutUsage);
        WriteNullableNumber(writer, "contextTokens", execution.Usage.ContextTokens);
        WriteUsageTokens(writer, execution.Usage.Tokens);
        writer.WriteStartArray("inputPorts");
        foreach (ExecutionInputPort port in execution.Request.InputPorts)
        {
            writer.WriteStartObject();
            writer.WriteString("name", port.Name.Value);
            writer.WriteString("kind", port.Kind.ToString());
            writer.WriteBoolean("required", port.Required);
            WriteNullableString(writer, "defaultText", port.DefaultText);
            WriteNullableString(writer, "description", port.Description);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteStartArray("inputs");
        foreach (ExecutionInputValue input in execution.Request.Inputs)
        {
            writer.WriteStartObject();
            writer.WriteString("port", input.Port.Value);
            writer.WriteString("text", input.Text);
            WriteNullableString(writer, "source", input.Source);
            WriteNullableString(writer, "sourceKey", input.SourceKey);
            WriteValueParts(writer, input.Parts);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteStartArray("outputPorts");
        foreach (ExecutionOutputPort port in execution.Request.OutputPorts)
        {
            writer.WriteStartObject();
            writer.WriteString("name", port.Name.Value);
            writer.WriteString("kind", port.Kind.ToString());
            writer.WriteBoolean("required", port.Required);
            writer.WriteBoolean("carriesTrigger", port.CarriesTrigger);
            WriteNullableString(writer, "description", port.Description);
            writer.WriteString("origin", port.Origin.ToString());
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteStartObject("outputs");
        WriteOutputSection(writer, "contract", execution.Outputs.Outputs.ContractOutputs);
        WriteOutputSection(writer, "executor", execution.Outputs.Outputs.ExecutorOutputs);
        writer.WriteEndObject();
        writer.WriteStartArray("failures");
        foreach (ExecutionFailure failure in execution.Failures)
        {
            writer.WriteStartObject();
            writer.WriteString("code", failure.Code);
            writer.WriteString("message", failure.Message);
            if (failure.Metadata is { } metadata)
            {
                writer.WriteStartObject("metadata");
                foreach ((string key, string value) in metadata)
                {
                    writer.WriteString(key, value);
                }

                writer.WriteEndObject();
            }
            else
            {
                writer.WriteNull("metadata");
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteStartObject("report");
        if (execution.Report.Data is { } data)
        {
            writer.WriteString("executor", data.Executor.Value);
            writer.WriteString("kind", data.Kind);
            writer.WriteString("phase", data.Phase.ToString());
            writer.WriteStartArray("fields");
            foreach (ExecutionReportField field in data.Fields)
            {
                writer.WriteStartObject();
                writer.WriteString("key", field.Key);
                WriteReportValue(writer, field.Value);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            WriteNullableString(writer, "detail", data.Detail);
        }
        else
        {
            writer.WriteString("error", string.Join("; ", execution.Report.Errors.Select(error => error.Description)));
            WriteErrors(writer, "errors", execution.Report.Errors);
        }

        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static void WriteReportValue(Utf8JsonWriter writer, ExecutionReportValue value)
    {
        switch (value)
        {
            case ExecutionReportValue.Text text:
                writer.WriteString("type", "text");
                writer.WriteString("text", text.Value);
                break;
            case ExecutionReportValue.Flag flag:
                writer.WriteString("type", "flag");
                writer.WriteBoolean("flag", flag.Value);
                break;
            case ExecutionReportValue.Count count:
                writer.WriteString("type", "count");
                if (count.Value is { } countValue)
                {
                    writer.WriteNumber("count", countValue);
                }
                else
                {
                    writer.WriteNull("count");
                }
                break;
            case ExecutionReportValue.Elapsed elapsed:
                writer.WriteString("type", "elapsed");
                if (elapsed.Value is { } span)
                {
                    writer.WriteNumber("elapsedMs", span.TotalMilliseconds);
                }
                else
                {
                    writer.WriteNull("elapsedMs");
                }
                break;
            case ExecutionReportValue.Requests requests:
                writer.WriteString("type", "requests");
                writer.WriteNumber("requests", requests.Total);
                writer.WriteNumber("withoutUsage", requests.WithoutUsage);
                break;
            case ExecutionReportValue.Tokens tokens:
                writer.WriteString("type", "tokens");
                WriteNullableNumber(writer, "input", tokens.Input);
                WriteNullableNumber(writer, "output", tokens.Output);
                WriteNullableNumber(writer, "total", tokens.Total);
                WriteNullableNumber(writer, "cachedInput", tokens.CachedInput);
                WriteNullableNumber(writer, "reasoning", tokens.Reasoning);
                break;
            case ExecutionReportValue.Context context:
                writer.WriteString("type", "context");
                WriteNullableNumber(writer, "context", context.Value);
                break;
            case ExecutionReportValue.Texts texts:
                writer.WriteString("type", "texts");
                WriteStrings(writer, "texts", texts.Values);
                break;
            default:
                throw new InvalidOperationException($"未知执行报告取值类型 {value.GetType().Name}。");
        }
    }

    private static void WriteFlowTemplate(Utf8JsonWriter writer, FlowTemplateView flow)
    {
        writer.WriteStartObject();
        writer.WriteString("name", flow.Name);
        writer.WriteString("kind", flow.Kind);
        WriteNullableString(writer, "engine", flow.Engine);
        WriteNullableString(writer, "description", flow.Description);
        writer.WriteString("implementation", flow.Implementation.Value);
        WriteFlowStartPorts(writer, flow.StartPorts);
        WriteFlowSteps(writer, flow.Steps, includeState: false);
        WriteFlowGroups(writer, flow.Groups);
        WriteFlowAttributes(writer, flow.Attributes);
        writer.WriteEndObject();
    }

    private static void WriteFlowView(Utf8JsonWriter writer, FlowView view)
    {
        writer.WriteString("name", view.Name);
        writer.WriteString("kind", view.Kind);
        WriteNullableString(writer, "description", view.Description);
        writer.WriteString("implementation", view.Implementation.Value);
        WriteFlowPorts(writer, "startPorts", view.StartPorts);
        WriteFlowSteps(writer, view.Steps, includeState: true);
        WriteFlowGroups(writer, view.Groups);
        WriteFlowAttributes(writer, view.Attributes);
    }

    private static void WriteFlowStartPorts(Utf8JsonWriter writer, IReadOnlyList<FlowStartPortView> ports)
    {
        writer.WriteStartArray("startPorts");
        foreach (FlowStartPortView port in ports)
        {
            writer.WriteStartObject();
            writer.WriteString("name", port.Name);
            writer.WriteString("kind", port.Kind);
            WriteNullableString(writer, "description", port.Description);
            WriteNullableString(writer, "default", port.Default);
            WriteNullableString(writer, "value", port.Value);
            writer.WriteString("inputKind", port.InputKind.ToString());
            WriteNullableString(writer, "hostInput", port.HostInput);
            writer.WriteBoolean("constant", port.Constant);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteFlowPorts(Utf8JsonWriter writer, string name, IReadOnlyList<FlowPortView> ports)
    {
        writer.WriteStartArray(name);
        foreach (FlowPortView port in ports)
        {
            WriteFlowPort(writer, port);
        }

        writer.WriteEndArray();
    }

    private static void WriteFlowPort(Utf8JsonWriter writer, FlowPortView port)
    {
        writer.WriteStartObject();
        writer.WriteString("name", port.Name);
        writer.WriteString("kind", port.Kind);
        WriteNullableString(writer, "text", port.Text);
        writer.WriteBoolean("fires", port.Fires);
        writer.WriteBoolean("constant", port.Constant);
        writer.WriteBoolean("static", port.Static);
        writer.WriteEndObject();
    }

    private static void WriteFlowSteps(Utf8JsonWriter writer, IReadOnlyList<FlowStepView> steps, bool includeState)
    {
        writer.WriteStartArray("steps");
        foreach (FlowStepView step in steps)
        {
            writer.WriteStartObject();
            writer.WriteString("path", step.Path);
            writer.WriteString("label", step.Label);
            writer.WriteString("kind", step.Kind);
            if (includeState)
            {
                writer.WriteString("state", step.State.ToString());
            }

            writer.WriteString("executor", step.Executor.Value);
            WriteNullableString(writer, "groupPath", step.GroupPath);
            writer.WriteString("instance", step.Instance);
            writer.WriteNumber("executionCount", step.ExecutionCount);
            writer.WriteNumber("maxExecutions", step.MaxExecutions);
            writer.WriteBoolean("canRestore", step.CanRestore);
            WriteNullableString(writer, "block", step.Block);
            WriteNullableString(writer, "model", step.Model);
            writer.WriteStartArray("inputs");
            foreach (FlowPortView port in step.Inputs)
            {
                WriteFlowPort(writer, port);
            }

            writer.WriteEndArray();
            writer.WriteStartArray("outputs");
            foreach (FlowPortView port in step.Outputs)
            {
                WriteFlowPort(writer, port);
            }

            writer.WriteEndArray();
            WriteFlowAttributes(writer, step.Attributes);
            writer.WriteStartArray("sourceBindings");
            foreach (FlowSourceBinding binding in step.SourceBindings)
            {
                writer.WriteStartObject();
                writer.WriteStartArray("links");
                foreach (FlowSourceLink link in binding.Links)
                {
                    writer.WriteStartObject();
                    writer.WriteString("input", link.Input);
                    writer.WriteString("source", link.Source);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteStartArray("executions");
            foreach (FlowExecutionView execution in step.Executions)
            {
                writer.WriteStartObject();
                writer.WriteNumber("id", execution.Id);
                writer.WriteString("state", execution.State.ToString());
                WriteNullableString(writer, "progress", execution.Progress);
                writer.WriteNumber("round", execution.Round);
                writer.WriteString("instance", execution.Instance);
                writer.WriteString("createdAt", execution.CreatedAt);
                WriteNullableDateTime(writer, "startedAt", execution.StartedAt);
                WriteNullableDateTime(writer, "finishedAt", execution.FinishedAt);
                WriteNullableNumber(writer, "continuedFrom", execution.ContinuedFrom);
                WriteFlowPorts(writer, "outputs", execution.Outputs);
                writer.WriteStartArray("failures");
                foreach (ExecutionFailure failure in execution.Failures)
                {
                    writer.WriteStartObject();
                    writer.WriteString("code", failure.Code);
                    writer.WriteString("message", failure.Message);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteFlowGroups(Utf8JsonWriter writer, IReadOnlyList<FlowGroupView> groups)
    {
        writer.WriteStartArray("groups");
        foreach (FlowGroupView group in groups)
        {
            writer.WriteStartObject();
            writer.WriteString("path", group.Path);
            writer.WriteString("label", group.Label);
            WriteStrings(writer, "members", group.Members);
            WriteNullableString(writer, "parentGroupPath", group.ParentGroupPath);
            writer.WriteString("state", group.State.ToString());
            WriteNullableString(writer, "typeName", group.TypeName);
            writer.WriteString("instance", group.Instance);
            WriteStrings(writer, "instances", group.Instances);
            writer.WriteNumber("maxExecutions", group.MaxExecutions);
            writer.WriteNumber("publicationCount", group.PublicationCount);
            WriteFlowPorts(writer, "inputs", group.Inputs);
            WriteFlowPorts(writer, "outputs", group.Outputs);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteFlowAttributes(Utf8JsonWriter writer, IReadOnlyList<FlowAttributeView> attributes)
    {
        writer.WriteStartArray("attributes");
        foreach (FlowAttributeView attribute in attributes)
        {
            writer.WriteStartObject();
            writer.WriteString("name", attribute.Name);
            writer.WriteString("value", attribute.Value);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteSession(Utf8JsonWriter writer, SessionView session)
    {
        writer.WriteStartObject();
        writer.WriteString("id", session.Id.Value);
        writer.WriteString("title", session.Title);
        writer.WriteString("model", session.Model);
        writer.WriteString("language", session.Language);
        writer.WriteString("modeKey", session.ModeKey);
        writer.WriteString("modeLabel", session.ModeLabel);
        writer.WriteString("tools", session.Tools);
        writer.WriteString("state", session.State.ToString());
        writer.WriteBoolean("busy", session.Busy);
        writer.WriteNumber("rounds", session.Rounds);
        writer.WriteString("createdAt", session.CreatedAt);
        writer.WriteString("lastActivityAt", session.LastActivityAt);
        writer.WriteEndObject();
    }


    private static void WriteErrors(Utf8JsonWriter writer, string name, IReadOnlyList<Error> errors)
    {
        writer.WriteStartArray(name);
        foreach (Error error in errors)
        {
            writer.WriteStartObject();
            writer.WriteString("code", error.Code);
            writer.WriteString("description", error.Description);
            writer.WriteString("type", error.Type.ToString());
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteUsageTokens(Utf8JsonWriter writer, TokenUsage tokens)
    {
        writer.WriteStartObject("tokens");
        WriteNullableNumber(writer, "input", tokens.Input);
        WriteNullableNumber(writer, "output", tokens.Output);
        WriteNullableNumber(writer, "total", tokens.Total);
        WriteNullableNumber(writer, "cachedInput", tokens.CachedInput);
        WriteNullableNumber(writer, "reasoning", tokens.Reasoning);
        writer.WriteEndObject();
    }

    private static void WriteValueParts(Utf8JsonWriter writer, IReadOnlyList<ExecutionValuePart> parts)
    {
        writer.WriteStartArray("parts");
        foreach (ExecutionValuePart part in parts)
        {
            writer.WriteStartObject();
            writer.WriteString("text", part.Text);
            WriteNullableString(writer, "source", part.Source);
            WriteNullableString(writer, "sourceKey", part.SourceKey);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteOutputSection(
        Utf8JsonWriter writer,
        string name,
        IReadOnlyDictionary<PortName, ExecutionOutputValue> values)
    {
        writer.WriteStartArray(name);
        foreach ((PortName port, ExecutionOutputValue value) in values)
        {
            writer.WriteStartObject();
            writer.WriteString("port", port.Value);
            WriteNullableString(writer, "text", value.Text);
            writer.WriteBoolean("fires", value.Fires);
            WriteValueParts(writer, value.Parts);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    /// <summary>握手应答写出。</summary>
    public static string Handshake(string version, DateTimeOffset serverTime, StartupSummary summary, IReadOnlyList<Error> warnings, IReadOnlyList<Error> recoveryFailures) =>
        Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteString("version", version);
            writer.WriteNumber("serverTime", serverTime.ToUnixTimeMilliseconds());
            WriteNullableString(writer, "model", summary.Model);
            writer.WriteNumber("providers", summary.Providers);
            writer.WriteNumber("models", summary.Models);
            writer.WriteNumber("flows", summary.Flows);
            writer.WriteNumber("tools", summary.Tools);
            WriteErrors(writer, "warnings", warnings);
            WriteErrors(writer, "recoveryFailures", recoveryFailures);
            writer.WriteEndObject();
        });

    private static void WriteNullableString(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is null)
        {
            writer.WriteNull(name);
        }
        else
        {
            writer.WriteString(name, value);
        }
    }

    private static void WriteNullableDateTime(Utf8JsonWriter writer, string name, DateTimeOffset? value)
    {
        if (value is { } time)
        {
            writer.WriteString(name, time);
        }
        else
        {
            writer.WriteNull(name);
        }
    }

    private static void WriteNullableNumber(Utf8JsonWriter writer, string name, long? value)
    {
        if (value is { } number)
        {
            writer.WriteNumber(name, number);
        }
        else
        {
            writer.WriteNull(name);
        }
    }

    private static void WriteStrings(Utf8JsonWriter writer, string name, IReadOnlyList<string> values)
    {
        writer.WriteStartArray(name);
        foreach (string value in values)
        {
            writer.WriteStringValue(value);
        }

        writer.WriteEndArray();
    }

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string Cleared(IReadOnlyList<TaskId> ids) =>
        Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteStartArray("cleared");
            foreach (TaskId id in ids)
            {
                writer.WriteStringValue(id.Value);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        });

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string Imported(FlowImportView imported) =>
        Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteString("target", imported.Target);
            writer.WriteNumber("flows", imported.Flows);
            writer.WriteNumber("nodes", imported.Nodes);
            WriteStrings(writer, "notes", imported.Notes);
            writer.WriteEndObject();
        });

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string Selection(ModelSelectionView selected) =>
        Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteBoolean("changed", selected.Changed);
            WriteEffect(writer, selected.Effect);
            writer.WriteEndObject();
        });

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string Removal(ModelRemovalView removed) =>
        Write(writer =>
        {
            writer.WriteStartObject();
            WriteEffect(writer, removed.Effect);
            WriteErrors(writer, "failures", removed.Failures);
            writer.WriteEndObject();
        });

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string Exported(string path) =>
        Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteString("path", path);
            writer.WriteEndObject();
        });

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string CatalogImported(CatalogImportView imported) =>
        Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteString("source", imported.Source);
            WriteStrings(writer, "notes", imported.Notes);
            WriteStrings(writer, "placeholderProviders", imported.PlaceholderProviders);
            writer.WriteEndObject();
        });

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string Effect(ChangeEffectView effect) =>
        Write(writer =>
        {
            writer.WriteStartObject();
            WriteEffect(writer, effect);
            writer.WriteEndObject();
        });

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string Notice(ExecutionNotice notice) =>
        Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteString("level", notice.Level.ToString());
            writer.WriteString("text", notice.Text);
            writer.WriteEndObject();
        });

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string TaskIdEvent(TaskId id) =>
        Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteString("id", id.Value);
            writer.WriteEndObject();
        });

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string TurnEvent(DialogueTurnArrival arrival) =>
        Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteString("session", arrival.Session.Value);
            writer.WriteBoolean("succeeded", arrival.Succeeded);
            WriteErrors(writer, "errors", arrival.Errors);
            writer.WriteEndObject();
        });

    /// <summary>传输协议 JSON 文本写出或读取。</summary>
    public static string StreamEvent(DialogueStreamUpdate update) => update switch
    {
        DialogueStreamUpdate.Input input => Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteString("kind", "input");
            writer.WriteString("session", input.Session.Value);
            writer.WriteString("text", input.Text);
            writer.WriteEndObject();
        }),
        DialogueStreamUpdate.Reply reply => Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteString("kind", "reply");
            writer.WriteString("session", reply.Session.Value);
            writer.WriteString("delta", reply.Delta);
            writer.WriteEndObject();
        }),
        DialogueStreamUpdate.Block block => Write(writer =>
        {
            writer.WriteStartObject();
            writer.WriteString("kind", "block");
            writer.WriteString("session", block.Session.Value);
            writer.WriteString("key", block.Key);
            writer.WriteString("blockKind", block.Kind);
            writer.WriteString("text", block.Text);
            writer.WriteString("level", block.Level.ToString());
            writer.WriteEndObject();
        }),
        _ => throw new InvalidOperationException($"未知流式更新类型 {update.GetType().Name}。"),
    };

    private static void WriteEffect(Utf8JsonWriter writer, ChangeEffectView effect)
    {
        writer.WriteBoolean("requiresRestart", effect.RequiresRestart);
        writer.WriteBoolean("invalidatesHistory", effect.InvalidatesHistory);
        writer.WriteBoolean("affectsNewDialogueSessions", effect.AffectsNewDialogueSessions);
    }

    private static string Write(Action<Utf8JsonWriter> write)
    {
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            write(writer);
        }

        return System.Text.Encoding.UTF8.GetString(buffer.ToArray());
    }
}
