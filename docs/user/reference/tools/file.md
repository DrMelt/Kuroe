# 文件

文件工具分 `file/read` 与 `file/write` 两组，白名单写 `file` 放行两组，写 `file/read` 只放行读取。

## 函数

| 函数 | 参数 | 作用 |
| --- | --- | --- |
| `file/read/ReadFile` | `path` 必填，`from`、`to`、`tail`、`maxChars` 可选 | 读取文本文件指定行号范围或末尾行的原文 |
| `file/read/SearchText` | `pattern` 必填，`paths`、`include`、`exclude` 可选，`regex`、`unique`、`firstPerFile`、`includeText` 开关 | 在路径范围内按字面文本或正则搜索，返回每个匹配的起止行号与行内偏移，可选返回匹配内容 |
| `file/read/ListDirectory` | `path`、`include`、`exclude`、`depth`、`kind` 可选，`recursive` 开关 | 列出目录条目，可递归、按深度、按类型与名称筛选 |
| `file/read/GetFileInfo` | `path` 必填 | 取文件的字节大小、创建、修改、访问时间与只读、隐藏、系统、归档属性 |
| `file/write/WriteFile` | `path`、`content` 必填，`encoding` 可选，`append` 开关 | 覆盖或追加写入文本，文件不存在时创建，父目录缺失时自动创建 |
| `file/write/ReplaceText` | `paths`、`pattern`、`replacement` 必填，`include`、`exclude`、`encoding` 可选，`regex`、`dryRun` 开关 | 在多个文本文件中按字面文本或正则批量替换 |
| `file/write/MoveFile` | `source`、`target` 必填 | 移动文件或目录，同目录改名为重命名，目标已存在时拒绝 |
| `file/write/DeleteFile` | `path` 必填，`recursive` 开关 | 删除文件或目录，目录缺省只删除空目录，路径基准目录本身拒绝删除 |

`MoveFile` 的目标落在源目录之内时拒绝，目标父目录缺失时自动创建。`DeleteFile` 的 `recursive` 开关为真时连同目录内容一起删除。

## 路径

路径相对工具的工作路径。给出的路径参数在调用前校验，必须落在工作路径内，越界、空字符串或空白都拒绝；可省略的路径参数省略时取工作路径。校验按字符串进行，不解析符号链接与目录联接点。路径校验不是执行期隔离，见[安全与权限](../../usage/security-and-permissions.md)。

全部函数的 `data` 给出 `basePath`，是工作路径的绝对路径。`data` 中的路径字段与 `ListDirectory` 的条目路径都相对 `basePath`，基准目录本身写成 `.`。

全部路径参数拒绝工作路径下的 `.kuroe` 与 `.git`。

## 名称筛选

`include` 与 `exclude` 只匹配文件名或目录名，不匹配完整路径，也不匹配文件内容。

| 项目 | 规则 |
| --- | --- |
| 通配符 | `*` 匹配零个或多个字符，`?` 匹配一个字符 |
| 大小写 | 区分大小写，所有平台一致 |
| 匹配对象 | 文件名或目录名，不含目录部分 |
| 作用深度 | 任意深度 |
| 优先级 | `exclude` 优先于 `include` |
| 空列表 | 不限制 |
| 空条目 | 拒绝 |
| 路径分隔符 | 拒绝 |
| `.` 与 `..` | 拒绝 |
| 字符范围 | 不支持 `[]` |

`include` 在搜索与替换中只筛选文件，在 `ListDirectory` 中筛选输出条目。搜索、替换与列举都会继续遍历目录，以便发现深层匹配项。

`exclude` 同时筛选文件与目录。目录名命中时整棵子树不再进入。显式给出的文件路径同样受名称筛选约束。

排除采用剪枝语义，与 PowerShell `-Exclude` 的枚举后过滤不同。

## 搜索

`SearchText` 在 `paths` 给出的目录或文件内搜索。`paths` 省略或为空数组时搜索路径基准目录，写成单个字符串时按一个路径处理；目录递归展开，文件按单个文件处理，多个范围重叠时按完整路径去重。

匹配在解码后的原文上进行，不归一换行，也不转换 `pattern`。CRLF、CR 与 LF 是不同字符，换行符按普通字符参与匹配。`regex` 为假时 `pattern` 按字面文本匹配，为真时按 .NET 正则表达式解释。`pattern` 只拒绝空文本，纯空白按原样匹配。正则使用 .NET 默认锚点与点号语义，`^` 与 `$` 不按行锚定，`.` 默认不匹配换行；需要跨行时使用模式中的实际换行字符或内联选项 `(?s)`。零宽匹配计入出现次数。正则使用非回溯引擎，不支持环视、反向引用、原子组、条件构造、`\G` 与平衡组，遇到时整次调用拒绝；非法正则同样拒绝。匹配区分大小写，需要忽略大小时在正则模式下用内联选项 `(?i)` 或 `(?i:...)`，按固定区域性比较。每个非重叠匹配单独返回。结果按文件的相对路径顺序与匹配起点升序排列。

`includeText` 为假时，每个匹配只给出相对 `basePath` 的 `path`、`line`、`offset`、`endLine` 与 `endOffset`。`line` 是起始行号，从 1 起；`offset` 是起始位置在起始行内的偏移，从 0 起；`endLine` 与 `endOffset` 是结束位置，结束位置不包含在匹配内。

`includeText` 为真时，另外给出 `text`、`length` 与 `truncated`。`text` 是原文匹配内容，换行原样保留，最多 1000 个字符；超过上限时返回原文前缀，不添加省略号，`truncated` 为真。`length` 是完整匹配的字符数。`includeText` 缺省为假。

`unique` 为真时要求 `pattern` 在范围内恰好出现 1 次，出现次数按非重叠匹配计，同一行多处按多次计。出现 0 次或多次时调用失败；出现多次时列出已定位的匹配位置，`includeText` 为真时同时列出匹配内容。扫描在第二次出现后停止，判定不受展示预算影响。

`firstPerFile` 为真时每个文件只返回首个匹配，与 `unique` 互斥。

结果 `data` 给出 `matches`、`scannedFiles`、`occurrences` 与 `truncated`。`truncated` 表示展示预算耗尽，或返回的匹配内容被截断。无匹配时 `matches` 为空并报告扫描的文件数。递归跳过路径准入规则命中的目录，即工作路径下的 `.kuroe` 与 `.git`，跳过重解析点目录、无法读取的文件与目录、无法解码的文件以及二进制文件。构建产物与导出资料不单独排除，用 `paths`、`include` 与 `exclude` 收窄范围。

## 批量替换

`ReplaceText` 在 `paths` 给出的目录或文件内批量替换。`paths` 必填，用于限定替换范围，写成单个字符串时按一个路径处理；目录递归展开，文件按单个文件处理，多个范围重叠时按完整路径去重。

`regex` 为假时 `pattern` 按字面文本匹配，为真时按 .NET 正则表达式解释，`pattern` 与正则引擎限制均与 `SearchText` 相同。匹配在解码后的原文上进行，不归一 `pattern` 或文件内容，CRLF、CR 与 LF 是不同字符。正则使用 .NET 默认锚点与点号语义，`^` 与 `$` 不按行锚定；需要跨行时使用模式中的实际换行字符或内联选项 `(?s)`。每个文件替换全部不重叠匹配，单次扫描，替换文本里出现 `pattern` 不会再次匹配。`regex` 为真时 `replacement` 按 .NET 替换模板解释，支持 `$0`、`$1`、`${name}`、`$$` 与 `$&`，未知分组引用按字面写入。`replacement` 原样写入，不转换换行，捕获内容中的换行也保持原文；未匹配内容保持原样。字面模式 `pattern` 与 `replacement` 相同会拒绝；正则模式允许，实际没有变化时不写入。

写回默认保留每个文件检测到的编码与 BOM，识别 UTF-8、UTF-16 与 UTF-32 的 BOM，没有 BOM 时按 UTF-8 无 BOM。`encoding` 给出时所有写回文件使用该编码，支持 `utf-8`、`utf-8-bom`、`utf-16`、`utf-16be`。

每个候选文件整段读入内存后匹配与写回。递归跳过路径准入规则命中的目录、名称排除命中的目录、重解析点目录与二进制文件。单个文件读取或写入失败时记录失败并继续处理其余文件，没有回滚；无法按检测到的编码解码的文件按读取失败处理。`dryRun` 为真时只报告将发生的替换，不写入文件。

`data` 给出逐文件结果、扫描文件数、修改文件数、替换处数、是否预演、截断前总数与截断标记。`data.files` 最多给出 200 条逐文件结果，超过时 `truncated` 为真；修改文件数与替换处数按全部结果给出。每条结果给出相对 `basePath` 的文件路径、替换处数、匹配起始行与失败原因，同一行的多处只列一个行号。每个文件的匹配行号最多给出 100 个，超过时 `linesTruncated` 为真，`totalLines` 给出截断前的行号总数。

## 列举

`ListDirectory` 缺省只列直接子项。`recursive` 为真时递归全部层级。`depth` 给出时按最大层级递归，`1` 只列直接子项，`2` 包含下一层，不能与 `recursive` 同时给出。

`kind` 取 `all`、`file` 或 `directory`，缺省 `all`。

输出相对 `basePath` 的路径，条目路径不带尾分隔符，目录与文件由 `type` 区分。结果按相对路径序数排序，`data.entries` 超过 200 条时截断，`data` 给出截断前总数 `totalEntries` 与截断标记 `truncated`。目录遍历跳过路径准入命中的目录、名称排除命中的目录与重解析点目录。

## 文本

`ReadFile` 按 UTF-8 解码，带 BOM 时识别。`data` 的 `path` 相对 `basePath`，`from` 是文本起始行号，`to` 是 `text` 覆盖到的最后一行，字符预算截断时该行可能只有前缀。空文件视为一行空行，`from` 与 `to` 均为 1。`text` 给出范围内的原文，`toBeyondEnd` 表示结束行超出文件尾，字符预算先触发时为假，`truncated` 表示内容因字符预算被截断。`maxChars` 是正文总字符上限，缺省 10000，取值 1 到 50000。起始行超出文件长度时拒绝；`to` 省略或超出时读到文件尾。

`tail` 读取末尾指定行数，与 `from`、`to` 互斥。尾部行超过 `maxChars` 时从最早的行开始省略，只剩一行时截断该行。

`WriteFile` 的写回编码由 `encoding` 指定，支持 `utf-8`、`utf-8-bom`、`utf-16`、`utf-16be`，缺省 `utf-8` 不带 BOM。`append` 为真时追加到文件末尾，空文件写入编码前导，非空文件不重复写前导。`ReplaceText` 的写回编码缺省保留各文件检测到的编码与 BOM。工具不限制写入内容、替换模式与替换文本的字符长度。

文件信息的时间按本地时区输出，属性只报只读、隐藏、系统、归档。