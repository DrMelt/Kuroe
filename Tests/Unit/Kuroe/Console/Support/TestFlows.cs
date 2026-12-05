namespace Kuroe.Console.Tests.Support;

/// <summary>测试共享的流程模板 JSON。</summary>
public static class TestFlows
{
    /// <summary>审批节点把计划放行给执行节点。</summary>
    public const string ReviewFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
              { "Name": "制定计划", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "计划", "Type": "Text" }], "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] },
              { "Name": "审阅", "Kind": "Approval", "Parameters": { "Question": "确认计划" }, "Inputs": [{ "Name": "计划", "Type": "Signal" }], "From": [ { "计划": "制定计划@计划" } ] },
              { "Name": "分配执行", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Parameters": { "Tools": ["GetLocalTime"] }, "Inputs": [{ "Name": "任务" }, { "Name": "批准", "Type": "Signal" }], "From": [ { "任务": "制定计划@计划", "批准": "审阅@计划" } ] }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>根输入节点后接一个实施节点：回答后下游执行消费回答。</summary>
    public const string InputFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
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
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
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

    /// <summary>开始声明目标与风格两个输入端口，执行节点按端口接两个输入。</summary>
    public const string MultiStartFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "风格", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "风格" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标", "风格": "@风格" } ], "Nodes": [
                  {
                    "Name": "实施",
                    "Kind": "Llm",
                    "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                    "Inputs": [{ "Name": "目标" }, { "Name": "风格" }],
                    "From": [{ "目标": "@目标", "风格": "@风格" }]
                  }
                ]
              }
            }
          ]
        }
        """;

    /// <summary>开始端口带固定值：固定端口只作为上下文，不带值的端口才询问。</summary>
    public const string FixedStartFlow = """
        {
          "Flows": [
            {
              "Name": "固定",
              "Ports": [
                { "Name": "目标", "Type": "Text" },
                { "Name": "风格", "Type": "Text", "Value": "简洁" },
                { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": {
                "Name": "实施",
                "Kind": "Llm",
                "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                "Inputs": [{ "Name": "目标" }, { "Name": "风格" }],
                "From": [{ "目标": "@目标", "风格": "@风格" }]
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

    /// <summary>执行节点声明输出端口但不交回，任务停在阻塞，用于重新执行命令的装配。</summary>
    public const string BlockingFlow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ], "Nodes": [
                  { "Name": "计划", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ] },
                  { "Name": "修订", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "Inputs": [{ "Name": "结论" }], "From": [ { "结论": "计划@结论" } ] }
                ]
              }
            }
          ]
        }
        """;
}
