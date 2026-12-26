using Kuroe.Host.FlowIntegration.HostInput;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.FlowIntegration.Example;

/// <summary>内置示例集合。</summary>
internal static class FlowExampleCatalog
{
    private static FlowExample QuickStart { get; } = new(
        "快速开始",
        "按目标撰写一篇短文并保存到本次任务目录",
        Path.Combine("flows", "快速开始.flow.json"),
        FlowText,
        new Dictionary<PortName, string>
        {
            [new PortName("任务目录")] = StartSources.Task,
            [new PortName("模型")] = StartSources.Model,
        });

    /// <summary>全部内置示例。</summary>
    public static IReadOnlyList<FlowExample> All { get; } = [QuickStart];

    private const string FlowText = """
        {
          "Flows": [
            {
              "Name": "快速开始",
              "Description": "按目标撰写一篇短文并保存到本次任务目录",
              "Ports": [
                { "Name": "目标", "Type": "Text", "Mode": "Constant" },
                { "Name": "任务目录", "Type": "Text", "Mode": "Constant" },
                { "Name": "模型", "Type": "Text", "Mode": "Constant" }
              ],
              "Root": {
                "Name": "整体",
                "Kind": "Container",
                "Inputs": [
                  { "Name": "目标", "Type": "Text" },
                  { "Name": "任务目录", "Type": "Text" },
                  { "Name": "模型", "Type": "Text" }
                ],
                "Forwarding": {
                  "目标": "Constant",
                  "任务目录": "Constant",
                  "模型": "Constant"
                },
                "Bindings": {
                  "目标": "@目标",
                  "任务目录": "@任务目录",
                  "模型": "@模型"
                },
                "Nodes": [
                  {
                    "Name": "撰写",
                    "Kind": "Llm",
                    "Emission": "Once",
                    "Parameters": {
                      "Model": "模型",
                      "PromptInputs": ["目标"],
                      "Prompt": "按目标撰写一篇短文。"
                    },
                    "Inputs": [
                      { "Name": "目标", "Type": "Text" },
                      { "Name": "模型", "Type": "Text" }
                    ],
                    "Bindings": { "目标": "@目标", "模型": "@模型" },
                    "Outputs": [{ "Name": "正文", "Type": "Text", "Mode": "Constant" }]
                  },
                  {
                    "Name": "保存",
                    "Kind": "FileWrite",
                    "Parameters": {
                      "Path": "{root}/快速开始定稿.md",
                      "Variables": { "root": "任务目录" }
                    },
                    "Inputs": [
                      { "Name": "正文", "Type": "Text" },
                      { "Name": "任务目录", "Type": "Text" }
                    ],
                    "Bindings": {
                      "正文": "撰写@正文",
                      "任务目录": "@任务目录"
                    },
                    "Outputs": [{ "Name": "完成", "Type": "Signal" }]
                  }
                ]
              }
            }
          ]
        }
        """;
}