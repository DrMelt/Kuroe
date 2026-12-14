using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kuroe.Host.Ability.Tool.Surface.Contract.Arguments;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTools;

/// <summary>上报无法完成的输入。</summary>
internal sealed record CannotCompleteInput(
    [property: JsonRequired, Description("无法完成的原因")] string Reason) : IToolInput;

/// <summary>交回端口值的输入。动态端口形状由执行声明决定，实参按原文读取。</summary>
internal sealed record PortInput(
    [property: JsonRequired, Description("端口名到值的 JSON 对象")] JsonElement ValuesJson) : IToolInput;

/// <summary>没有端口声明时交回端口值的输入 schema 来源。</summary>
internal sealed record PortTextInput(
    [property: JsonRequired, Description("端口名到值的 JSON 对象")] string ValuesJson) : IToolInput;