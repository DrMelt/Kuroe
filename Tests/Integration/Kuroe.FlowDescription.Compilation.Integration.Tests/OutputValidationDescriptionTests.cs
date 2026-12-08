using ErrorOr;
using Kuroe.Flow.Graph.Shared.StaticGraph;
using Kuroe.FlowDescription.Description.Shared;
using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.FlowDescription.Compilation.Integration.Tests;

/// <summary>输出校验规则经描述、编译到定义的落地：规则随执行配置进入定义，端口校验在编译期通过或被拒。</summary>
public sealed class OutputValidationDescriptionTests
{
    private static readonly FlowName Default = new("默认");

    [Fact(DisplayName = "带规则的流程描述经编译后定义携带规则，端口校验通过")]
    public void Rules_reach_the_compiled_definition()
    {
        FlowGraph compiled = Compile(FlowWithRules);

        IReadOnlyList<NodeSpec> members = Assert.IsType<IReadOnlyList<NodeSpec>>(
            compiled.Definition.RootNode.Nodes,
            exactMatch: false);
        NodeSpec implement = Assert.Single(members);
        OutputValidation validation = Assert.IsType<OutputValidation>(implement.Spec?.OutputValidation);
        OutputRule rule = Assert.Single(validation.Rules);
        Assert.Equal("必交", rule.Name);
        Assert.Equal("结论与完成至少要交回一项", rule.Message);

        OutputExpression.All all = Assert.IsType<OutputExpression.All>(rule.Expression);
        Assert.Equal(2, all.Operands.Count);
        Assert.Equal("结论", Assert.IsType<OutputExpression.Port>(all.Operands[0]).Name.Value);
        OutputExpression.Port unfired = Assert.IsType<OutputExpression.Port>(all.Operands[1]);
        Assert.Equal(("完成", TriggerState.Unfired), (unfired.Name.Value, unfired.State));
    }

    [Fact(DisplayName = "规则引用未声明的输出端口在编译期被拒")]
    public void Rule_referencing_an_unknown_port_is_rejected()
    {
        ErrorOr<IReadOnlyList<FlowGraph>> compiled =
            GraphCompilerTestHelper.Compile(TestTypeFiles.Registry(), Read(FlowWithUnknownPortRule));

        Assert.True(compiled.IsError);
        Assert.Equal(
            ["流程 默认 的节点 实施：输出校验规则 必交 的端口 不存在 不是可交回的输出端口。"],
            compiled.ErrorsOrEmptyList.Select(error => error.Description));
    }

    [Fact(DisplayName = "固定常量输出端口不能被规则引用")]
    public void Fixed_constant_port_cannot_be_referenced()
    {
        ErrorOr<IReadOnlyList<FlowGraph>> compiled =
            GraphCompilerTestHelper.Compile(TestTypeFiles.Registry(), Read(FlowWithFixedPortRule));

        Assert.True(compiled.IsError);
        Assert.Equal(
            ["流程 默认 的节点 实施：输出校验规则 必交 的端口 版本 不是可交回的输出端口。"],
            compiled.ErrorsOrEmptyList.Select(error => error.Description));
    }

    [Fact(DisplayName = "库定义里的规则经引用实例继承到定义")]
    public void Library_rules_reach_a_reference_instance()
    {
        FlowGraph compiled = Compile(LibraryWithRulesFlow);

        IReadOnlyList<NodeSpec> members = Assert.IsType<IReadOnlyList<NodeSpec>>(
            compiled.Definition.RootNode.Nodes,
            exactMatch: false);
        OutputValidation validation = Assert.IsType<OutputValidation>(Assert.Single(members).Spec?.OutputValidation);

        Assert.Equal("必交", Assert.Single(validation.Rules).Name);
    }

    [Fact(DisplayName = "库容器成员写规则时端口不在可交回集合被拒")]
    public void Library_member_rules_are_validated()
    {
        ErrorOr<IReadOnlyList<FlowGraph>> compiled =
            GraphCompilerTestHelper.Compile(TestTypeFiles.Registry(), Read(LibraryMemberWithUnknownPort));

        Assert.True(compiled.IsError);
        Assert.Contains(compiled.ErrorsOrEmptyList, error => error.Description
            == "节点库定义 实施：输出校验规则 必交 的端口 不存在 不是可交回的输出端口。");
    }

    private static FlowGraph Compile(string json)
    {
        ErrorOr<IReadOnlyList<FlowGraph>> compiled =
            GraphCompilerTestHelper.Compile(TestTypeFiles.Registry(), Read(json));

        Assert.False(compiled.IsError,
            string.Join("；", compiled.ErrorsOrEmptyList.Select(error => error.Description)));

        return compiled.Value.Single(flow => flow.Definition.Name == Default);
    }

    private static FlowDescriptionSet Read(string json) =>
        FlowDescriptionSetSource.Read(json).ThrowIfError();

    /// <summary>库执行定义声明规则，引用处实例继承库定义的规则。</summary>
    private const string LibraryWithRulesFlow = """
        {
          "Nodes": [
            {
              "Name": "审查",
              "Kind": "Llm",
              "Outputs": [{ "Name": "结论" }],
              "OutputValidation": [
                { "Name": "必交", "Expression": { "Port": "结论" } }
              ]
            }
          ],
          "Flows": [
            {
              "Name": "默认",
              "Ports": [
                { "Name": "目标", "Type": "Text" },
                { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }
              ],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }],
                "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                "From": [ { "目标": "@目标" } ],
                "Nodes": [
                  { "Label": "审查实例", "Use": "审查", "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                    "From": [ { "目标": "@目标" } ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>库执行定义的规则引用了一个没有声明的输出端口，库校验阶段拒绝。</summary>
    private const string LibraryMemberWithUnknownPort = """
        {
          "Nodes": [
            {
              "Name": "实施",
              "Kind": "Llm",
              "Outputs": [{ "Name": "结论" }],
              "OutputValidation": [
                { "Name": "必交", "Expression": { "Port": "不存在" } }
              ]
            }
          ]
        }
        """;

    /// <summary>执行节点声明两个动态输出端口，规则引用这两个端口。</summary>
    private const string FlowWithRules = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [
                { "Name": "目标", "Type": "Text" },
                { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }
              ],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }],
                "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                "From": [ { "目标": "@目标" } ],
                "Nodes": [
                  {
                    "Name": "实施",
                    "Kind": "Llm",
                    "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                    "Outputs": [{ "Name": "结论" }, { "Name": "完成", "Type": "Signal" }],
                    "From": [ { "目标": "@目标" } ],
                    "OutputValidation": [
                      {
                        "Name": "必交",
                        "Expression": { "All": [ { "Port": "结论" }, { "Port": { "Name": "完成", "State": "Unfired" } } ] },
                        "Message": "结论与完成至少要交回一项"
                      }
                    ]
                  }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>规则引用了一个节点没有声明的输出端口。</summary>
    private const string FlowWithUnknownPortRule = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [
                { "Name": "目标", "Type": "Text" },
                { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }
              ],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }],
                "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                "From": [ { "目标": "@目标" } ],
                "Nodes": [
                  {
                    "Name": "实施",
                    "Kind": "Llm",
                    "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                    "Outputs": [{ "Name": "结论" }],
                    "From": [ { "目标": "@目标" } ],
                    "OutputValidation": [ { "Name": "必交", "Expression": { "Port": "不存在" } } ]
                  }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>规则引用了带固定值的常量输出端口，固定值由声明给出，不经执行交回。</summary>
    private const string FlowWithFixedPortRule = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [
                { "Name": "目标", "Type": "Text" },
                { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }
              ],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }],
                "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                "From": [ { "目标": "@目标" } ],
                "Nodes": [
                  {
                    "Name": "实施",
                    "Kind": "Llm",
                    "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                    "Outputs": [{ "Name": "版本", "Mode": "Constant", "Value": "v1" }],
                    "From": [ { "目标": "@目标" } ],
                    "OutputValidation": [ { "Name": "必交", "Expression": { "Port": "版本" } } ]
                  }
                ]
              }
            }
          ]
        }
        """;
}