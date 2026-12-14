using Kuroe.FlowDescription.Definition.Contract.Model;

namespace Kuroe.FlowDescription.Semantics.Contract;

/// <summary>语义诊断：节点定位与说明。</summary>
public sealed record FlowSemanticDiagnostic(NodePath Path, string Message);