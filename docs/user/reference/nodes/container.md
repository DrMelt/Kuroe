# 容器

`Kind: Container` 组合成员并限定作用域，自身不执行，对外只暴露 `Outputs` 声明的端口。

## 字段

| 字段         | 含义                                                        |
| ------------ | ----------------------------------------------------------- |
| `Nodes`      | 有序子节点，至少一个                                        |
| `Inputs`     | 传入端口，不使用 `Mode`，每个端口声明 `Role`                 |
| `Forwarding` | 传入端口对成员的转发方式，写 `Constant` 或 `Signal`；未写时按容器接线与成员读取推断 |
| `Bindings`   | Constant 传入端口到父作用域来源的绑定                         |
| `From`       | Signal 传入端口到父作用域来源的连接，只有一组                 |
| `Outputs`    | 对外端口，`Ref` 写 `成员@端口` 或 `@本节点 Constant 转发输入` |

容器的外部接线与执行节点一致：Constant 传入端口写在 `Bindings`，Signal 传入端口写在 `From`，`Bindings` 的写法见[端口与模式](../flow-definition.md#端口与模式)。内联容器连接自身声明的 `Inputs`，引用容器连接库定义声明的 `Inputs`。值写 `来源@端口` 或 `@更外层端口`，容器自身的接线在父作用域求值，来源必须在容器外部。根容器的 `From` 与 `Bindings` 可以取 `@端口`。容器输入不支持 `Default`，每个输入必须由 `Bindings` 或 `From` 提供来源。

`Forwarding: Constant` 的输入在容器实例建立时取定文本，成员经 `Bindings` 读取 `@端口`，不参与版本与门控。`Forwarding: Signal` 的输入保留来源版本与触发位，成员经 `From` 读取 `@端口`，参与启动组；Signal 输入只能接 `From`，Constant 输入只能接 `Bindings` 或容器自身接线。未写 `Forwarding` 时，Flow 描述按容器自身的绑定与成员读取推断；新文件建议显式写全。

容器只写一组 `From`，组内覆盖全部 Signal 输入。成员经 `@端口` 读取的 Signal 来源必须唯一，多组会让同一个 `@端口` 对应多个来源。`From` 的控制连接可以写 `Condition: Negative`，来源端口必须是触发端口；条件只门控本次发布，不改变成员读取到的内容。

成员可见范围见[概念](../concepts.md#作用域)。容器不可声明 `Emission` 与 `Parameters`，字段表为空，写了 `Parameters` 即报字段不属于该类型。`MaxExecutions` 是容器自身发布次数上限，不传给成员，未写时没有上限。图流程中外部 Trigger 门控的新版本建立新容器实例，实例标识由父实例、容器路径与序号组成；子树节点使用新实例记录，旧实例记录保留；旧实例保存节点进展、端口发布、Constant 转发文本、阻塞与重新执行目标；成员发布只刷新当前实例的容器发布。MAF 容器发布次数也按父容器 Trigger 门控版本计数，根级容器按一次运行计数。

容器输出与其他节点使用同一形状。`Ref` 来源可以是本节点 Constant 转发输入或子树内成员的输出端口，常量性与类型必须一致；动态输出转发成员产出，常量输出由 `Value` 或成员常量提供。容器发布是快照，版本、触发位与动态输出内容在发布时确定，成员后续变化在下一次发布时生效。`Mode: Trigger` 的输出按来源触发值门控下游，内容发布或非契约来源没有触发位时按 true。Signal 输入只门控容器发布，来源为 false 时抑制本次发布，Signal 输入自身的新版本不驱动发布。

## 示例

```json
{
  "Name": "成稿",
  "Kind": "Container",
  "Inputs": [
    { "Name": "大纲", "Type": "Text", "Role": "Content" },
    { "Name": "MODEL_NAME", "Type": "Text", "Role": "Configuration" }
  ],
  "Forwarding": { "大纲": "Constant", "MODEL_NAME": "Constant" },
  "Outputs": [{ "Name": "全文", "Type": "Text", "Mode": "Constant", "Ref": "撰写@正文" }],
  "Nodes": [
    { "Label": "撰写", "Use": "撰写正文", "Bindings": { "大纲": "@大纲", "MODEL_NAME": "@MODEL_NAME" } }
  ]
}
```