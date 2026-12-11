# 架构测试

项目引用、跨层类型与执行写入口的约束由 `Tests/Architecture` 下的测试固定。新增引用、跨层类型或执行写入口时先补齐或调整对应断言。

## 覆盖范围

| 文件 | 覆盖 |
| --- | --- |
| `RepositoryStructureTests` | 仓库结构、`InternalsVisibleTo` 目标、共享测试工程引用、编译集成测试与宿主分离、测试应用共享包集中声明 |
| `ProjectLayoutTests` | 源项目名与目录、产品与通用分组、域目录与结构文档一致、流程集成子域、通用项目引用边界、测试类型目录、单元测试镜像、解决方案项目清单、命名空间根 |
| `KernelAreaTests` | Kernel 只引用 Kernel、输入项目边界 |
| `KernelControlTests` | 控制共享契约、流程运行期、流程模板目录、恢复按身份解析 |
| `KernelExecutionTests` | 执行契约与共享项目、执行状态机归属、执行记录来源 |
| `KernelTaskTests` | 任务域与任务注册表、任务快照装配归属、执行记录来源标识、任务动作与执行归属、工作树状态改动面 |
| `PresentationBoundaryTests` | 表现共享层与任务表现层的引用边界、表现段与页面形态归属、执行表现目录的登记口径、报告负载读取与展示名归属、六种执行器各自携带表现提供者、提供者不按执行器种类分支、流程装配处按身份登记内置提供者、控制台页面契约不持快照也不引用界面库、段映射与页面形态选择各在一处、页面形态注册表的登记与启动期校验、执行详情输出与错误段、报告身份核对、树节点色调映射、执行器与流程实现不引用 Console |
| `RecordPersistenceTests` | 图记录边界、持久化项目引用边界、任务持久化不出现流程模型、记录种类常量与编解码器随实现存放 |
| `FlowAreaTests` | 编译契约的引用边界、图流程与 MAF 流程不引用宿主目录、流程库只引用流程与内核契约、图共享层只引用描述层与契约层、图编译引用语义层与描述契约、图执行接口命名、流程实现按职责拆分端口、图状态保存执行上下文 |
| `FlowDescriptionBoundaryTests` | 描述、定义、语义与编译四个共享层逐层引用，语义共享层只依赖定义，编译核心只依赖语义共享层，JSON 层只依赖描述层与格式契约 |
| `InjectionBoundaryTests` | 目标实现不构造语义实现，语义实现只由宿主组合根提供 |
| `NodeRunnerTests` | 节点引用自身运行器实现、共享节点不引用流程实现、图流程装配引用输入与审批运行器、运行器不引用节点与图、运行期能力中性、运行器共享契约无项目引用 |
| `HostAndToolBoundaryTests` | 除交互终端外宿主入口不引用图运行期与图共享层、交互终端只引用图共享层与图契约层、文件访问共享项不依赖同模块核心、工具共享项只引用工具契约共享层，不引用工具实现与文件访问核心、工具契约项目不引用平台路径、宿主开始输入只引用中性契约、内置示例只引用宿主装配与中性契约 |
| `AssistantBoundaryTests` | 助手宿主只依赖代码流程、对话宿主与代码流程分区 |
| `MafBoundaryTests` | MAF 与 Kernel 契约的引用关系、MAF 运行期不引用流程区域、MAF 装配不引用宿主装配、MAF 流程实现不引用图流程区域、文档装配只引用流程描述的定义、编译与语义 |
| `GlobalStateTests` | 静态成员只允许不可变常量与纯函数、时钟随机源与环境只在系统适配器与组合根读取、按源码路径豁免 |

## 项目与目录约束

`ProjectLayoutTests` 固定项目布局。

- 源项目名由 `Source` 下的目录段以点连接得到，末级目录为 `Core` 时省略该段，其他层目录保留。
- `Source/Kuroe` 放产品项目，`Source` 根的 `Files` 与 `Process` 放通用库；通用库不引用 `Source/Kuroe` 下的项目。
- 镜像单元测试位于 `Tests/Unit`，目录按源项目目录镜像，项目名为源项目名加 `.Tests`。
- 集成测试位于 `Tests/Integration`，架构测试位于 `Tests/Architecture`。
- 测试支持项目位于 `Tests/Support`，项目名以 `.TestSupport` 结尾，目录名为项目名。
- `Kuroe.Architecture.Tests`、`Kuroe.Integration.Tests` 与 `Kuroe.FlowDescription.Compilation.Integration.Tests` 按测试类型放置，不镜像源项目。
- `Kuroe.slnx` 包含全部源项目与测试项目且不重复。
- 命名空间根取项目名，类型由项目名定位，由 `ProjectLayoutTests` 校验。