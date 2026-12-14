namespace Kuroe.FlowDescription.Semantics.Contract;

/// <summary>一个启动组：组内输入全部齐备且满足触发条件时组成立，组间按声明序选择首个有新版本的组。</summary>
public sealed record FlowInputGroup(int Index, IReadOnlyList<FlowSemanticInput> Inputs);