# Kuroe.Host.Ability.Tool

工具载体与工具面：函数定义、调用上下文、工具源、调用记录、路径与路径变量契约，以及按执行组合工具路径的规则。模型可调用的全部能力都由这里声明。

## 职责

- 工具载体：按执行给出函数声明与调用体，声明是模型可调用的全部能力。
- 工具源：装配期提供函数定义，运行期按执行上下文创建本轮可用的载体，只有落在本轮工具面内的条目才创建。
- 函数定义：路径、说明、参数、返回 schema、互斥参数组与路径变量，不含调用体与运行期状态。
- 参数声明：参数由值形态与使用规则表达。值形态为文本、文本列表、布尔、JSON 类型与完整 schema，负责 schema、取值与出现判断；使用规则为必填、默认值与路径策略。非法组合不能构造。
- 参数构造：具体值形态由 `ToolParameterFactory` 创建，`ToolParameter` 只依赖抽象 `ToolParameterShape`。
- 类型化参数：JSON 类型由 `JsonTypeInfo<T>` 声明，schema 由类型元数据生成，调用体通过 `ToolArguments.Value<T>` 读取强类型值。
- 路径策略：路径不是参数值形态，`ToolPathPolicy` 与 `ToolPathRule` 单独声明哪些文本参数按路径解析。`ToolPathBinding` 在绑定期把规则与文本参数结合，路径准入与解析由绑定承担。
- 调用上下文：端口访问、执行请求入口、轮次与上限、本轮工具面、工具变量到端口的映射与工作路径。
- 调用记录与实参：工具路径、参数文本、执行耗时与结果，参数文本由实参生成，实参既接受模型给的 JSON 也接受已解析的同义形式。
- 路径与路径变量契约：工具路径与变量名的装载期约束，流程编译按它校验节点映射。
- 工具路径组合：执行白名单、按需附上的端口交回能力，以及所有执行共有的上报与查看通道。
- 结果交回：统一 JSON envelope，成功写 `ok`、`elapsedSeconds` 与 `data`，失败写 `ok`、`elapsedSeconds` 与 `errors`。
- 返回 schema：每个函数定义必须显式给出返回 schema，模型侧通过 `AIFunction.ReturnJsonSchema` 读取。缺少返回 schema 的定义不能绑定为可调用函数。
- 类型化 data：工具 data 由类型定义，source-generated `JsonSerializerContext` 同时序列化实际 payload 与生成 data schema，实际 JSON 与 schema 不分别维护。
- schema 补充：无法由静态类型完整表达的字段用 `ToolSchemaAttribute` 在属性上补充 schema 片段。
- 调用错误：拒绝与失败的错误码与构造，渲染为 JSON 错误对象，不进入宿主错误链路。
- 参数校验：`ToolCallValidation` 在调用体执行前统一检查互斥参数组、必填参数与绑定后的路径参数，失败以错误交回模型。

## 边界外

- 不含具体工具实现。
- 不含工具文件读写与注册。
- 不含流程实现、图与节点。
- 不含模型调用。
