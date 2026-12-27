# dotnet

`dotnet` 工具分 `dotnet/read` 与 `dotnet/write` 两组，白名单写 `dotnet` 放行两组。全部函数执行 PATH 中的 `dotnet` 命令，命令在工作路径里执行，不在交互模式下运行。

## 函数

| 函数                       | 参数                                           | 超时 | 输出上限 |
| -------------------------- | ---------------------------------------------- | ---- | -------- |
| `dotnet/read/Info`         | 无                                             | 120  | 8000     |
| `dotnet/read/ListSdks`     | 无                                             | 120  | 8000     |
| `dotnet/read/ListPackages` | `project` 可选，`outdated` 开关                | 300  | 8000     |
| `dotnet/read/NugetSources` | 无                                             | 120  | 8000     |
| `dotnet/read/VerifyFormat` | `project`、`severity` 可选                     | 600  | 8000     |
| `dotnet/write/Build`       | `project`、`configuration` 可选                | 600  | 8000     |
| `dotnet/write/Test`        | `project`、`filter` 可选                       | 600  | 8000     |
| `dotnet/write/TestMtp`     | `project` 与 `solution` 二选一，`coverage` 开关 | 600  | 8000     |
| `dotnet/write/Run`         | `project` 可选，`arguments` 可选列表           | 600  | 8000     |
| `dotnet/write/Restore`     | `project` 可选                                 | 600  | 8000     |
| `dotnet/write/Format`      | `project`、`severity` 可选                     | 600  | 8000     |
| `dotnet/write/Publish`     | `project`、`configuration` 可选                | 600  | 8000     |
| `dotnet/write/AddPackage`  | `project` 可选，`package` 必填，`version` 可选 | 300  | 8000     |

`project` 与 `solution` 是路径参数，按工作路径解析，越出工作路径时调用被拒绝且不启动进程；展开进命令行的是解析后的绝对路径，命令回显与 dotnet 输出里的项目路径也是绝对路径。`package`、`configuration`、`filter`、`severity`、`version` 是模型给出的值，以 `-` 开头的实参在启动进程前被拒绝。

- `dotnet run` 的项目只能由 `--project` 指定，位置参数是传给应用的参数。
- `Run` 以 `--project` 传入 `project`，省略时不传该选项，由 `dotnet run` 在工作路径里查找项目。
- `arguments` 是传给应用的参数列表，写在 `--` 之后原样传入，允许以 `-` 开头，省略时不传 `--`。含空格的参数由模型按列表元素给出。

## 格式整理

| 函数 | 行为 |
| --- | --- |
| `dotnet/write/Format` | 按项目里的格式设置整理源码 |
| `dotnet/read/VerifyFormat` | 只校验不改动文件，存在待整理的文件时命令以非零退出码结束 |

`severity` 是诊断严重级别，可选 `info`、`warn`、`error`，省略时不传 `--severity`，由 `dotnet format` 使用自身缺省级别；`VerifyFormat` 的取值与省略规则与 `Format` 相同。退出码与输出按命令结果原样交回。

## MTP 测试

`project` 是测试项目路径，`solution` 是解决方案路径，两者二选一，同时给出时调用被拒绝。两者分别对应 `--project` 与 `--solution`，都不给时由 `dotnet test` 在工作路径里查找。

- 命令以 `--ignore-exit-code 8` 忽略未发现测试的退出码，并在 `--verbosity quiet` 之后以 `-- --report-trx` 让每个测试应用生成 TRX 报告。
- 指定解决方案时 `dotnet test` 把 `--` 之后的选项转给各个测试应用。
- 目标测试项目必须引用 `Microsoft.Testing.Extensions.TrxReport`，缺少扩展时测试应用把 `--report-trx` 当作未知选项并以退出码 5 结束。
- 报告写到工作路径下的 `TestResults`。

`coverage` 为真时：

- 命令增加 `--results-directory-layout per-module`，并在 `--` 之后追加 `--coverage`、`--coverage-output-format cobertura` 与 `--coverage-output coverage.cobertura.xml`。
- 每个测试模块的报告写到自己的测试结果目录，路径为 `TestResults/<项目>/<框架>_<运行时>/coverage.cobertura.xml`，报告是 cobertura XML。
- 目标测试项目必须引用 `Microsoft.Testing.Extensions.CodeCoverage`，缺少扩展时测试应用把 `--coverage` 当作未知选项并以退出码 5 结束。
- 测试程序集默认不参与覆盖率。

命令合并 stdout 与 stderr 交回，`data` 给出 `invocation`、`exitCode`、`output` 与 `truncated`。`invocation` 含 `program`、`arguments` 与 `workingDirectory`。超时与输出上限见上表。