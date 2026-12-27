# 契约工具

执行节点由引擎自动附上契约工具，不需要写进 `Tools` 白名单。

契约工具与其他工具一样返回统一 JSON：成功为 `{ "ok": true, "elapsedSeconds": ..., "data": ... }`，失败为 `{ "ok": false, "elapsedSeconds": ..., "errors": [...] }`。规则状态与契约状态都在 `data` 内。

| 路径                     | 参数         | 作用                                                 |
| ------------------------ | ------------ | ---------------------------------------------------- |
| `SubmitPortValues`       | `valuesJson` | 提交本轮命名输出端口的值                             |
| `GetStatus`              | 无           | 查看节点、轮次、状态、尚缺端口、输出规则状态与已上报的无法完成原因 |
| `ReportCannotComplete`   | `reason`     | 上报本轮无法完成并给出原因                           |
| `WithdrawCannotComplete` | 无           | 撤回本轮无法完成的上报                               |

## SubmitPortValues

声明产出方为契约且必填的 `Text` 或 `Signal` 输出端口的执行节点自动附上 `SubmitPortValues`。执行器产出的端口不进入交回 schema；Llm 的 `Context` 输出由执行器从 `ContextInputs` 产出。

`valuesJson` 是端口名到值的 JSON 对象。规则如下：

| 项目 | 规则 |
| --- | --- |
| 顶层键 | 端口名，按原文精确匹配并区分大小写，首尾空白按端口名规则去掉 |
| 未声明端口 | 拒绝 |
| 部分提交 | 一次可以只提交部分端口，未提交的端口保留先前的值 |
| 重复提交 | 再次提交同一端口会覆盖先前的值 |
| schema 来源 | 按本轮端口声明生成，模型的唯一依据是它 |

下面列出形状供人阅读：

| 端口 | 交回形状 |
| --- | --- |
| `Text` | 文本 |
| `Signal` | 空文本或端口名 |
| 承载触发的 `Text` | 带 `text` 与 `trigger` 的对象，如 `{ "结论": { "text": "完成", "trigger": false } }` |
| 承载触发的 `Signal` | 带 `trigger` 的对象，如 `{ "信号": { "trigger": true } }` |

本轮执行带有输出规则时：

- 承载触发的端口在 schema 里多出 `triggerRequirement`，取值是规则对该端口触发位的最终要求：要求触发、要求不触发，或触发位参与同组计数的要求。
- 规则没有涉及该端口、规则要求互相矛盾时不写 `triggerRequirement`；它只陈述触发位要求，不改变哪些端口必填，也不改变 `text` 与 `trigger` 的字段要求。
- schema 根上出现 `constraints` 数组，按规则声明序列出每条规则的 `name`、可选 `message`、`expression` 与 `ports`。
- `expression` 是规则的实际约束语义，按五类表达式形状递归写出，`Port` 显式给出 `Name` 与 `Required`；`Required` 是规则要求的状态，不是当前状态。
- `constraints` 只供模型理解约束，不参与交回校验；没有规则时不写该键。

`trigger` 必须写出，是本次产出的触发值。下游如何使用这个值由连接的触发条件决定，见[流程定义](../flow-definition.md#上游接线)。`text` 与 `trigger` 也按原文匹配，`trigger` 只写在端口对象内，不是顶层端口名。

## 其他工具

`GetStatus` 只读当前执行契约，不改变状态。它按当前输出状态给出每条输出规则的结果：`Satisfied`、`Violated` 或 `Pending`，并列出规则表达式与引用端口的当前状态。成功回执也带出同一份规则状态。`ReportCannotComplete` 只在确实做不了时调用，能完成时直接结束本轮即可。

```json
{
  "ok": true,
  "elapsedSeconds": 0.12,
  "data": {
    "step": "实施",
    "attempt": 1,
    "maxAttempts": 5,
    "state": "Running",
    "cannotComplete": null,
    "outstanding": [],
    "rules": [
      {
        "name": "路由互斥",
        "outcome": "Satisfied",
        "expression": {
          "Count": {
            "Operands": [
              { "Port": { "Name": "继续实施信号", "Required": "Fired" } },
              { "Port": { "Name": "目标达成信号", "Required": "Fired" } }
            ],
            "Comparison": "Exactly",
            "Value": 1
          }
        },
        "actual": {
          "继续实施信号": "Fired",
          "目标达成信号": "Unfired"
        }
      }
    ],
    "nextAction": "complete"
  }
}
```

- `message` 在规则声明了提示文本时出现。
- `expression` 中的 `Port.Required` 是规则要求的状态，`actual` 是端口当前状态，只列规则引用的端口。
- `nextAction` 给出本轮后续动作：`submit` 表示仍需交回端口，`withdraw` 表示先撤回无法完成上报，`complete` 表示可以收口。
- 尚缺的端口见 `outstanding`，已上报的原因见 `cannotComplete`。

上报无法完成后本轮不能交回端口，`SubmitPortValues` 会被拒绝并提示撤回；已交回端口的执行也不能再上报无法完成。`WithdrawCannotComplete` 撤回上报，撤回后才能继续交回端口。

- 以无法完成收口的执行记为失败，不产生端口产出，流程按失败停在阻塞。
- 执行收口前必须产出全部执行输出端口，缺任一端口即输出不完整、执行失败，不分产出方、也不分必填与否。未产出时同一执行内追问最多两次，仍缺则执行失败并停在阻塞，见[Llm](../nodes/llm.md)。
- 输出不完整与规则失败是两种结局。前者说明声明的输出端口没有全部产出，后者说明端口已齐备但组合不满足节点声明的输出规则，规则的写法见[流程定义](../flow-definition.md#输出校验)。
- 两种失败都在错误文本末尾附引用端口的当前状态。状态查询与成功回执中的规则状态用 JSON 表示，`actual` 用 `Fired`、`Unfired` 与 `Missing` 区分端口状态。
- 恢复执行继承来源执行已交回的端口或无法完成原因。已交回端口无需再次提交，再次提交会覆盖先前的值。是否允许恢复由节点类型判断，见[任务与执行](../../usage/tasks-and-execution.md#暂停与恢复)与[Llm](../nodes/llm.md)。
