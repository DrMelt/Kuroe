# Kuroe.Host.Ability.Tool.Contract.Shared

工具契约与调用模型：模型可调用的工具声明、输入与返回 schema、调用、结果交回、路径与路径变量契约。模型可调用的全部能力都由这里声明。

## 职责

- 工具载体：给出函数声明与调用体，声明是模型可调用的全部能力。
- 函数定义：路径、说明、输入 schema、返回 schema 与路径变量，不含调用体、运行期状态与工作路径。
- 输入 schema：`ToolInputSchema` 按输入模型的 JSON 类型元数据生成，输入模型实现 `IToolInput`。输入 schema 不表达 null，null 与未给出同义。动态声明给出的 schema 原样承载。契约层不读取具体字段。
- 调用体：`ToolDefinition.BindData<TInput>` 绑定输入模型与调用体，实参按同一个 `JsonTypeInfo` 反序列化。无输入工具绑定无参调用体。
- 参数绑定：`ToolCallArguments` 只在调用边界承载原始实参。必填、类型与输入模型结构由 JSON 类型元数据给出，具体输入模型由工具实现维护。
- 工具参数规则：互斥参数至多给出一个的统一判定。
- 调用记录与实参：工具路径、参数文本、执行耗时与结果，参数文本由实参生成，实参既接受模型给的 JSON 也接受已解析的同义形式。
- 工具路径与路径变量契约：工具路径与变量名的装载期约束，流程编译按它校验节点映射。工具路径是工具层级位置，不是文件系统路径。
- 文件路径参数契约：`ToolFilePathScope` 按基准目录解析路径并限制在边界目录内，`ToolFilePathAccess` 按白名单与黑名单收窄准入。
- 工具契约目录：按工具定义给出的只读契约目录，承载工具路径与路径变量名。
- schema 角色类型：`ToolInputSchema`、`ToolDataSchema` 与 `ToolReturnSchema` 各自表达一种 schema 角色，生产入口按角色返回，装配入口按角色接收，原始 `JsonElement` 只在外部接口边界读取。
- 结果交回：统一 JSON envelope，成功写 `ok`、`elapsedSeconds` 与 `data`，失败写 `ok`、`elapsedSeconds` 与 `errors`。
- 返回 schema：工具定义按 data 类型元数据或 data schema 建立，`ToolDefinition.WithData` 由 `ToolDataSchema` 生成 `ToolReturnSchema`，模型侧通过 `AIFunction.ReturnJsonSchema` 读取原始 JSON。
- 类型化 data：工具 data 由类型定义，source-generated `JsonSerializerContext` 同时序列化实际 payload 与生成 `ToolDataSchema`，实际 JSON 与 schema 不分别维护。
- schema 补充：无法由静态类型完整表达的输入或 data 字段用 `ToolSchemaAttribute` 在属性上补充 schema 片段。
- 调用错误：拒绝与失败的错误码与构造，渲染为 JSON 错误对象，不进入宿主错误链路。
- 工具路径常量：交回、上报、撤回与状态查询四类契约工具的路径。

## 边界外

- 不含具体输入模型、具体参数值读取、业务校验与路径解析。
- 不含命令参数值语义与命令动态输入模型。
- 不含工作路径的声明与解析。
- 不含执行上下文、工具源与载体创建。
- 不含执行工具路径组合。
- 不含具体工具实现。
- 不含工具配置读取与注册。
- 不含流程实现、图与节点。
- 不含模型调用。