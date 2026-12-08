namespace Kuroe.Integration.Tests.Support;

/// <summary>测试共享的流程模板 JSON。</summary>
public static class TestFlows
{
    /// <summary>根输入节点后接一个实施节点：回答后下游执行消费回答。</summary>
    public const string InputFlow = """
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
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
                  { "Name": "用户输入", "Kind": "Input", "Parameters": { "Question": "请补充需要的背景" }, "Outputs": [{ "Name": "回答", "Type": "Text" }], "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] },
                  { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "回答" }], "From": [ { "回答": "用户输入@回答" } ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>并行分支：一分支停在输入等待回答，另一分支经审批节点停在待批准。</summary>
    public const string ParallelInputAndReviewFlow = """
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
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
                  {
                    "Name": "输入分支",
                    "Kind": "Container",
                    "Outputs": [{"Name": "回答"}], "Publish": { "Sources": { "回答": "用户输入@回答" } },
                    "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ], "Nodes": [
                      { "Name": "用户输入", "Kind": "Input", "Parameters": { "Question": "补充背景" }, "Outputs": [{ "Name": "回答", "Type": "Text" }], "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] }
                    ]
                  },
                  {
                    "Name": "审查分支",
                    "Kind": "Container",
                    "Outputs": [{"Name": "结论"}], "Publish": { "Sources": { "结论": "准备@结论" } },
                    "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
                      { "Name": "准备", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] }
                    ]
                  },
                  { "Name": "审阅", "Kind": "Approval", "Inputs": [{ "Name": "结论" }], "From": [ { "结论": "审查分支@结论" } ] },
                  { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "回答" }, { "Name": "结论" }], "From": [ { "回答": "输入分支@回答", "结论": "审阅@结论" } ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>两个并行输入节点：不带节点路径回答时要求点名。</summary>
    public const string TwoInputFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ], "Nodes": [
                  { "Name": "输入一", "Kind": "Input", "Parameters": { "Question": "问题一" }, "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] },
                  { "Name": "输入二", "Kind": "Input", "Parameters": { "Question": "问题二" }, "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>输入节点 From 上游：上游发布提供背景，输入节点提交即停驻等待回答。</summary>
    public const string InputFromUpstreamFlow = """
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
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
                  { "Name": "准备", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] },
                  { "Name": "用户输入", "Kind": "Input", "Parameters": { "Question": "补充背景" }, "Outputs": [{ "Name": "回答", "Type": "Text" }], "Inputs": [{ "Name": "结论" }], "From": [ { "结论": "准备@结论" } ] },
                  { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "回答" }], "From": [ { "回答": "用户输入@回答" } ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>挂点环：收话与回话互引，输入节点每轮回答发布后沿环回绕被消费，复位重挂等下一轮。</summary>
    public const string InputLoopFlow = """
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
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
                  { "Name": "收话", "Kind": "Input", "Parameters": { "Question": "请说" }, "Outputs": [{ "Name": "回答", "Type": "Text" }], "Inputs": [{ "Name": "目标" }, { "Name": "回复" }], "From": [ { "目标": "@目标", "回复": "回话@回复" } ] },
                  { "Name": "回话", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "回复", "Type": "Text" }], "Inputs": [{ "Name": "回答" }], "From": [ { "回答": "收话@回答" } ] }
                ]
              }
            }
          ]
        }
        """;
    /// <summary>两个并行实施节点：一支失败留恢复数据，另一支完成后把下游留在待处理队列。</summary>
    public const string ParallelRootFlow = """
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
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
                  { "Name": "先失败", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] },
                  { "Name": "后完成", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] },
                  { "Name": "下游", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "结论" }], "From": [ { "结论": "后完成@结论" } ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>五个并行实施节点：并发额度之外留下一个排队执行，用于验证暂停与恢复的重新排队。</summary>
    public const string ManyRootsFlow = """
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
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
                  { "Name": "一", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] },
                  { "Name": "二", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] },
                  { "Name": "三", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] },
                  { "Name": "四", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] },
                  { "Name": "五", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>声明输出端口的文本节点把命名段交给下游，下游按端口精确消费。</summary>
    public const string PortFlow = """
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
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
                  { "Name": "分析", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }, { "Name": "理由", "Type": "Text" }], "Parameters": { "Prompt": "给出结论与理由" }, "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] },
                  { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "结论" }], "From": [ { "结论": "分析@结论" } ] },
                  { "Name": "复盘", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "理由" }], "From": [ { "理由": "分析@理由" } ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>执行节点声明输出校验规则：触发端口必须交回触发值，规则失败时本轮收口失败。</summary>
    public const string OutputRuleFlow = """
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
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
                  { "Name": "分析", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text", "Mode": "Trigger" }], "OutputValidation": [ { "Name": "成稿", "Expression": { "Port": { "Name": "结论", "State": "Fired" } }, "Message": "结论必须触发" } ], "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>规则引用由执行器产出的 Context 端口：交回阶段该端口尚未产出故跳过规则，收口阶段端口齐备后按规则判定。</summary>
    public const string OutputRuleSettlementFlow = """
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
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
                  { "Name": "准备", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "计划", "Type": "Text" }], "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] },
                  { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "上下文", "Type": "Context" }], "OutputValidation": [ { "Name": "未收口", "Expression": { "Port": { "Name": "上下文", "State": "Unfired" } }, "Message": "上下文不该触发" } ], "Inputs": [{ "Name": "计划" }, { "Name": "上轮", "Type": "Context" }], "From": [ { "计划": "准备@计划", "上轮": "准备@计划" } ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>Signal 输出端口只交回端口名：下游的 Text 输入取它，取值不承载内容。</summary>
    public const string SignalPortFlow = """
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
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
                  { "Name": "动手", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "完成", "Type": "Signal" }], "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] },
                  { "Name": "收尾", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "标记" }], "From": [ { "标记": "动手@完成" } ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>执行节点用 Context 输入端口的声明绑定上下文输入：来源产出置于上下文开头，同时普通 Text 输入照常注入。</summary>
    public const string ContextInputFlow = """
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
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
                  { "Name": "准备", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] },
                  { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "结论" }, { "Name": "上下文", "Type": "Context" }], "From": [ { "结论": "准备@结论", "上下文": "准备@结论" } ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>下游消费上游声明的 Context 类型端口：上游执行的输入取值按统一结构整体注入。</summary>
    public const string ContextPortFlow = """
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
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
                  { "Name": "制定", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Parameters": { "Prompt": "写出计划" }, "Outputs": [{ "Name": "计划", "Type": "Text" }], "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] },
                  { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "计划" }, { "Name": "上轮", "Type": "Context" }], "Outputs": [{ "Name": "上下文", "Type": "Context" }], "From": [ { "计划": "制定@计划", "上轮": "制定@计划" } ] },
                  { "Name": "汇报", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "上下文" }], "From": [ { "上下文": "实施@上下文" } ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>声明恒定系统指令的文本节点：指令随执行装配进请求最前的系统指令通道。</summary>
    public const string SystemPromptFlow = """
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
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
                  { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Parameters": { "SystemPrompt": ["固定背景一", "固定背景二"] }, "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>库容器声明命名输出端口：装配层下游按 容器@端口 消费容器内成员的命名段。</summary>
    public const string ContainerOutputsFlow = """
        {
          "Nodes": [
            { "Name": "允许工具", "Kind": "Llm", "Parameters": { "Tools": ["GetLocalTime"] }, "Inputs": [{ "Name": "计划" }], "Outputs": [{ "Name": "结论", "Type": "Text" }, { "Name": "理由", "Type": "Text" }] },
            {
              "Name": "交付",
              "Kind": "Container",
              "Inputs": [{ "Name": "计划" }, { "Name": "MODEL_NAME", "Type": "Text" }],
              "Outputs": [{"Name": "结论"}, {"Name": "理由"}], "Publish": { "Sources": { "结论": "实施@结论", "理由": "实施@理由" } },
              "Nodes": [
                {
                  "Label": "实施",
                  "Use": "允许工具",
                  "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                  "From": [ { "计划": "@计划" } ]
                }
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
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
                  { "Name": "制定计划", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "计划", "Type": "Text" }], "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] },
                  {
                    "Label": "交付",
                    "Use": "交付",
                    "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                    "From": [ { "计划": "制定计划@计划" } ]
                  },
                  { "Name": "复盘", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "结论" }], "From": [ { "结论": "交付@结论" } ] }
                ]
              }
            }
          ]
        }
        """;
}
