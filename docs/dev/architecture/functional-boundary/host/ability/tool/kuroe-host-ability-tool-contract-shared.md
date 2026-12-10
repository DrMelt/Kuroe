# Kuroe.Host.Ability.Tool.Contract.Shared

工具契约与调用模型：模型可调用的工具声明、参数与返回 schema、调用、校验、路径规则与结果交回。模型可调用的全部能力都由这里声明。

## 职责

- 工具载体：给出函数声明与调用体，声明是模型可调用的全部能力。
- 函数定义：路径、说明、参数、返回 schema、互斥参数组与路径变量，不含调用体与运行期状态。
- 参数声明：参数由值形态与使用规则表达。抽象形态负责 schema、取值与出现判断，标准形态为文本、文本列表、布尔、JSON 类型与完整 schema；使用规则为必填、默认值与路径策略。非法组合不能构造。
- 参数构造：`ToolParameter` 只依赖抽象 `ToolParameterShape`，构造时校验值形态与必填规则；标准值形态与工厂由参数形态共享层提供。
- 类型化参数：JSON 类型由 `JsonTypeInfo<T>` 声明，schema 由类型元数据生成为 `ToolParameterSchema`，调用体通过 `ToolArguments.Value<T>` 读取强类型值。
- 路径策略：路径不是参数值形态，`ToolPathPolicy` 与 `ToolPathRule` 单独声明哪些文本参数按路径解析。`ToolPathBinding` 在绑定期把规则与文本参数结合，路径准入与解析由绑定承担。
- 调用记录与实参：工具路径、参数文本、执行耗时与结果，参数文本由实参生成，实参既接受模型给的 JSON 也接受已解析的同义形式。
- 路径与路径变量契约：工具路径与变量名的装载期约束，流程编译按它校验节点映射。
- 工具契约目录：按工具定义给出的只读契约目录。
- schema 角色类型：`ToolParameterSchema`、`ToolInputSchema`、`ToolDataSchema` 与 `ToolReturnSchema` 各自表达一种 schema 角色，生产入口按角色返回，装配入口按角色接收，原始 `JsonElement` 只在外部接口边界读取。
- 输入 schema：`ToolInputSchema` 按参数声明拼装对象 schema，模型请求只读取这一种形态。
- 结果交回：统一 JSON envelope，成功写 `ok`、`elapsedSeconds` 与 `data`，失败写 `ok`、`elapsedSeconds` 与 `errors`。
- 返回 schema：工具定义按 data 类型元数据或 data schema 建立，`ToolDefinition.WithData` 由 `ToolDataSchema` 生成 `ToolReturnSchema`，模型侧通过 `AIFunction.ReturnJsonSchema` 读取原始 JSON。
- 类型化 data：工具 data 由类型定义，source-generated `JsonSerializerContext` 同时序列化实际 payload 与生成 `ToolDataSchema`，实际 JSON 与 schema 不分别维护。
- schema 补充：无法由静态类型完整表达的字段用 `ToolSchemaAttribute` 在属性上补充 schema 片段。
- 调用错误：拒绝与失败的错误码与构造，渲染为 JSON 错误对象，不进入宿主错误链路。
- 参数校验：`ToolCallValidation` 在调用体执行前统一检查互斥参数组、必填参数与绑定后的路径参数，失败以错误交回模型。
- 工具路径常量：交回、上报、撤回与状态查询四类契约工具的路径。

## 边界外

- 不含具体值形态与参数构造。
- 不含执行上下文、工具源与载体创建。
- 不含工作路径解析与执行工具路径组合。
- 不含具体工具实现。
- 不含工具配置读取与注册。
- 不含流程实现、图与节点。
- 不含模型调用。