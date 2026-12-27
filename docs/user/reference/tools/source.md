# 导出资料

`source` 工具组只读随产物导出的源码与文档，由 Kuroe.Console 与 Kuroe.Server 的助手提供，Kuroe.Cli 不读取。导出目录是产物目录下的 `source/`，保留仓库相对路径，生成物与 `.docs` 参考资料不入内。

## 函数

| 函数                         | 参数                                                                                     | 作用                                                 |
| ---------------------------- | ---------------------------------------------------------------------------------------- | ---------------------------------------------------- |
| `source/ListSourceDirectory` | `path` 可选                                                                              | 列出导出目录内一个目录的直接子项，缺省列出导出目录根 |
| `source/ReadSourceFile`      | `path` 必填，`from`、`to`、`maxChars` 可选                                               | 读取导出目录内文件指定行号范围的原文，缺省读到文件尾 |

## 行为

| 项目 | 规则 |
| --- | --- |
| 路径解析 | 给出的路径相对导出目录解析，必须落在导出目录内，越界、空字符串与空白都拒绝 |
| `ListSourceDirectory` | `path` 省略时列出导出目录根 |
| `ReadSourceFile` | 行号从 1 起，`to` 省略或超出文件行数时读到文件尾 |
| `basePath` | 全部函数的 `data` 给出导出目录的绝对路径；`data` 中的路径都相对 `basePath`，导出目录根写成 `.` |
| `data.entries` | `ListSourceDirectory` 的每个条目给出相对 `basePath` 的 `path` 与 `type`；超过 200 条时截断，`data` 给出截断前总数 `totalEntries` 与截断标记 `truncated` |
| 文本读取 | `maxChars` 与 data 字段的含义与文件工具的 `ReadFile` 一致，见[文件](file.md#文本)；文本按 UTF-8 解码 |

导出目录随发布产物提供，产物与工作目录见[安装与运行](../../usage/install-and-run.md#工作目录)。