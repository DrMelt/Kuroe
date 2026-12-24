# 导出资料

`source` 工具组只读随产物导出的源码与文档，由 Kuroe.Console 与 Kuroe.Server 的助手提供，Kuroe.Cli 不读取。导出目录是产物目录下的 `source/`，保留仓库相对路径，生成物与 `.docs` 参考资料不入内。

## 函数

| 函数                         | 参数                                                                                     | 作用                                                 |
| ---------------------------- | ---------------------------------------------------------------------------------------- | ---------------------------------------------------- |
| `source/ListSourceDirectory` | `path` 可选                                                                              | 列出导出目录内一个目录的直接子项，缺省列出导出目录根 |
| `source/ReadSourceFile`      | `path` 必填，`from`、`to`、`maxChars` 可选                                               | 读取导出目录内文件指定行号范围的原文，缺省读到文件尾 |

## 行为

给出的路径相对导出目录解析，必须落在导出目录内，越界、空字符串与空白都拒绝；`ListSourceDirectory` 的 `path` 省略时列出导出目录根。`ReadSourceFile` 的行号从 1 起，`to` 省略或超出文件行数时读到文件尾。

全部函数的 `data` 给出 `basePath`，是导出目录的绝对路径。`data` 中的路径都相对 `basePath`，导出目录根写成 `.`。

`ListSourceDirectory` 的 `data.entries` 每个条目给出相对 `basePath` 的 `path` 与 `type`，超过 200 条时截断，`data` 给出截断前总数 `totalEntries` 与截断标记 `truncated`。

`maxChars` 与 data 字段的含义与文件工具的 `ReadFile` 一致，`from` 是文本起始行号，`to` 是 `text` 覆盖到的最后一行，字符预算截断时该行可能只有前缀，空文件视为一行空行且两者均为 1，见[文件](file.md#文本)。文本按 UTF-8 解码。

导出目录随发布产物提供，产物与工作目录见[安装与运行](../../usage/install-and-run.md#工作目录)。