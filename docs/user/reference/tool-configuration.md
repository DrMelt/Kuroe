# 工具配置

两个入口共用工具配置：节点 `Tools` 白名单限定可用工具，`.kuroe/config/tools.json` 声明命令模板工具。内置工具分组见[内置工具](tools/index.md)。

## 工具白名单

`Tools` 按工具路径前缀匹配，写上级路径放行整棵子树，写完整路径只放行单个函数，按原文大小写敏感。非法路径匹配不到任何工具，导入时报错。契约工具与 `GetToolSchema` 由执行节点自动附上，见[契约工具](tools/contract.md)与[内置工具](tools/index.md)。

## 命令模板工具

在工作目录 `.kuroe/config/tools.json` 里声明命令工具，启动时加载；文件不存在时没有命令工具，条目不合法时启动报错。路径变量由节点的 `ToolPorts` 映射到输入端口，见[流程定义](flow-definition.md#工具变量)。内置命令工具与配置工具共用同一套模板一致性校验，占位符、参数声明与路径变量必须互相吻合。下例 `RunDiff` 与 `RunLog` 同属 `git` 分组，白名单写 `git` 整组放行，写 `git/RunDiff` 只放行一个。

```json
{
  "Tools": [
    {
      "Name": "RunDiff",
      "Group": "git",
      "Description": "查看指定文件或目录相对 HEAD 的改动。",
      "Template": ["git", "diff", "{path}"],
      "Parameters": [
        { "Name": "path", "Description": "要查看的文件或目录路径", "Required": true, "Path": true, "Deny": [".kuroe"] }
      ]
    },
    {
      "Name": "RunLog",
      "Group": "git",
      "Description": "查看指定文件列表的提交历史。",
      "Template": ["git", "log", "--oneline", "--", "{files}"],
      "Parameters": [
        { "Name": "files", "Description": "限定查看的文件路径列表", "List": true, "Path": true, "Allow": ["Source", "docs"] }
      ]
    },
    {
      "Name": "RunCurl",
      "Description": "携带可省略的访问令牌请求一个 URL。",
      "Template": ["curl", "-f", { "Text": "Authorization: Bearer {token}", "When": { "Parameter": "token", "Is": "Given" } }, "{url}"],
      "Parameters": [
        { "Name": "token", "Description": "访问令牌，可省略" },
        { "Name": "url", "Description": "请求地址", "Required": true }
      ]
    },
    {
      "Name": "RunDiffCached",
      "Group": "git",
      "Description": "查看暂存区的改动统计。",
      "Template": ["git", "diff", { "Text": "--cached", "When": { "Parameter": "cached", "Flag": true } }, { "Text": "--stat", "When": { "Parameter": "stat", "Flag": true } }],
      "Parameters": [
        { "Name": "cached", "Description": "与暂存区比较，缺省为假", "Flag": true, "Default": false },
        { "Name": "stat", "Description": "只给改动统计，缺省为假", "Flag": true, "Default": false }
      ]
    }
  ]
}
```

| 字段             | 类型     | 含义                                                                                                                                                                     |
| ---------------- | -------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `Name`           | string   | 函数名，完整路径的末段；省略 `Group` 时完整路径即它，只能写字母、数字、下划线与连字符                                                                                    |
| `Group`          | string   | 分组，与 `Name` 拼出完整路径 `分组/函数名`，每段字符集同上，完整路径不能与其他工具重复                                                                                   |
| `Description`    | string   | 给模型的说明                                                                                                                                                             |
| `Template`       | array    | 命令行模板，元素是命令行文字或参数项对象，对象写法见[参数规则](#参数规则)                                                                                                |
| `Parameters`     | object[] | 参数声明，见参数规则                                                                                                                                                     |
| `Variables`      | string[] | 路径变量名；模板与 `WorkingPath` 引用的变量必须在此声明，`WorkingPath` 引用的变量自动并入；变量对模型不可见，不能与参数同名 |
| `WorkingPath`    | string   | 程序工作目录的模板，可含路径变量；缺省时取路径变量 `root` 的值，没有时取工作区根。模板里的相对路径按 `root` 的值解析，没有 `root` 时按工作区根解析 |
| `TimeoutSeconds` | int      | 命令超时秒数，缺省 120，最大 2147483                                                                                                                                     |
| `OutputLimit`    | int      | 命令输出上限，缺省 8000 字符                                                                                                                                             |

### 参数规则

- 标量参数：`Required` 为真时缺省即拒绝调用，可选参数缺省时对应参数项整体消失。缺省指未给出或 JSON null。
- `List` 声明字符串列表参数，模型以数组或单个字符串给出，单个字符串按单元素列表处理。列表参数写成独立的 `{files}` 项时逐项追加；写在参数项文字里时按索引配对后重复整个参数项，前缀与后缀随每个元素重复，如 `--files={files}` 展开为 `--files=a --files=b`。一个参数项可以含多个列表参数，各列表按位置一一对应，长度必须一致，不一致时拒绝调用；同一列表参数重复出现时使用同一个值。不传或空数组时该项消失，全部可选列表为空时整项消失，必填列表为空时拒绝调用。含列表参数的项里，其他标量参数缺省时拒绝调用。
- 模板参数项对象用 `Text` 给出命令行文字，用 `When` 给出出现条件，两个字段都必须给出。条件不成立时整个参数项去掉。字符串项内嵌的占位符缺省时保留字面量。不含占位符的项由 `When` 决定何时出现。
- `When` 是条件对象。出现判断写 `{ "Parameter": "参数名", "Is": "Missing" }` 或 `"Is": "Given"`，`Given` 表示实参给出了值，布尔为假也算给出；`Missing` 表示缺省、JSON null 或空列表。
- 布尔判断写 `{ "Parameter": "参数名", "Flag": true }` 或 `"Flag": false`，只用于布尔参数，判断补全后的值。
- 组合写 `{ "All": [条件] }`、`{ "Any": [条件] }` 或 `{ "Not": 条件 }`，可以嵌套。条件只能使用一种形态。原子条件必须给出 `Parameter`，并给出 `Is` 或 `Flag` 之一，两者不能同时出现。字段名不区分大小写，`Is` 的值不区分大小写。
- `Flag` 声明布尔开关，必须同时给出 `Default`。模板里用 `When` 的 `Flag` 判断关联该项，为真时整个参数项加入命令行，为假时去掉，参数本身不出现在命令行文字里。布尔参数不能同时是列表参数、必填参数或 `AllowLeadingDash`，也不能写成占位符。布尔参数必须被某个模板项的出现条件引用。
- 标量参数与列表参数的必填在展开命令行时统一检查，条件无法绕过必填，路径参数的必填同样在调用前拒绝。
- 参数值以 `-` 开头时拒绝，避免被程序当成开关。需要接受这种值时在参数上声明 `AllowLeadingDash`，声明后独立项、内嵌项与列表值都接受。变量值不检查，因为不来自模型实参。路径参数不适用这条规则，进入命令行时解析为绝对路径。
- `Path` 声明路径参数，模型给出的是路径。解析后必须落在工作路径内，绝对路径与 `..` 越出时拒绝。路径参数给空字符串或空白时拒绝，以 `:` 开头时也拒绝，避免被命令解释为路径魔法。可以是 `List`，逐项校验，任一项不通过即整次调用拒绝。路径参数不能是布尔参数，也不能声明 `AllowLeadingDash`，展开进命令行的是解析后的绝对路径。
- `Allow` 与 `Deny` 是路径参数的白名单与黑名单，只用于 `Path` 为真的参数。条目相对工作路径，必须是相对路径，不能是绝对路径或含 `..`。装载期只校验条目形态，运行期按工作路径解析。匹配按目录段前缀，`src` 覆盖 `src` 与 `src/...`，不覆盖 `src2`。黑名单优先，命中即拒绝；白名单非空时未命中即拒绝。

内置文件工具的路径规则见[文件](tools/file.md)。

## 路径与执行

工作路径按调用时的端口值展开，结果必须在工作区根内，越界时建立工具面报错。路径参数的解析基准与边界都是工作路径。路径校验只做字符串解析与归一，不解析符号链接、目录联接点与硬链接，传给命令的是解析后的绝对路径。

工具在工作路径指向的目录启动，stdout 与 stderr 合并成 `output` 交回模型。`data` 还给出 `invocation`、退出码与截断标记，`invocation` 含实际程序、实参与工作目录。超时与启动失败的说明仍以命令行开头，后接原因。输出按 UTF-8 解码，用本地代码页输出的 Windows 工具其文本可能乱码。参数项直接传入进程，不经 shell 解释，模板不支持管道与重定向。

`tools.json` 声明模型有权调用的命令，是命令执行边界所在。采纳外部目录前先检查模板与 `WorkingPath`。模板第一项是程序本身，不要把占位符嵌进 `cmd /c`、`bash -c` 这类 shell 命令串，模型实参里的元字符会被 shell 解释，等同于把任意命令执行能力交给模型。工具边界之外的进程权限见[安全与权限](../usage/security-and-permissions.md)。