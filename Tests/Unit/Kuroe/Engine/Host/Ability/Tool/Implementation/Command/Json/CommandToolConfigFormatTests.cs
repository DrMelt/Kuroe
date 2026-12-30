using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Host.Ability.Tool.Json;
using Kuroe.Host.Platform;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Tool.Implementation.Command.Json.Tests;

/// <summary>命令工具配置格式：解释与装配校验，条目不合法时一次给出全部错误。</summary>
public sealed class CommandToolConfigFormatTests
{
    private static readonly string[] SecretPaths = ["src/secret/token.txt"];

    private readonly CommandToolConfigFormat _format = new();

    [Fact(DisplayName = "格式标识为 tools.json")]
    public void FormatIdIsToolsJson() => Assert.Equal("tools.json", _format.Id);

    [Fact(DisplayName = "加载接受含标量与列表参数的定义")]
    public void LoadAcceptsValidDefinitionsWithScalarAndListParameters()
    {
        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded = Load("""
            {
              "Tools": [
                {
                  "Name": "RunDiff",
                  "Template": ["git", "diff", "{path}"],
                  "Parameters": [ { "Name": "path", "Required": true } ]
                },
                {
                  "Name": "RunLog",
                  "Template": ["git", "log", "--oneline", "--", "{files}"],
                  "Parameters": [ { "Name": "files", "List": true } ]
                }
              ]
            }
            """);
        Assert.False(loaded.IsError);

        ConfiguredTool diff = loaded.Value[0];
        Assert.Equal(new ToolPath("RunDiff"), diff.Definition.Path);
        Assert.Equal("git diff {path}", diff.Configuration);
        Assert.True(Required(diff, "path"));

        ConfiguredTool log = loaded.Value[1];
        Assert.Equal("git log --oneline -- {files}", log.Configuration);
        Assert.Equal("array", Property(log, "files").GetProperty("type").GetString());
        Assert.False(Required(log, "files"));
    }

    [Fact(DisplayName = "加载接受组成完整路径的路径组")]
    public void LoadAcceptsPathGroupFormingFullPath()
    {
        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded = Load("""
            {
              "Tools": [
                { "Name": "RunDiff", "Group": "git", "Template": ["git", "diff", "{path}"], "Parameters": [ { "Name": "path", "Required": true } ] }
              ]
            }
            """);
        Assert.False(loaded.IsError);

        ConfiguredTool tool = loaded.Value[0];
        Assert.Equal(new ToolPath("git/RunDiff"), tool.Definition.Path);
    }

    [Fact(DisplayName = "加载接受不同组中的同名工具")]
    public void LoadAcceptsTheSameNameInDifferentGroups()
    {
        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded = Load("""
            {
              "Tools": [
                { "Name": "RunDiff", "Group": "git", "Template": ["git", "diff"] },
                { "Name": "RunDiff", "Group": "hg", "Template": ["hg", "diff"] }
              ]
            }
            """);

        Assert.False(loaded.IsError);
        Assert.Equal(
            [new ToolPath("git/RunDiff"), new ToolPath("hg/RunDiff")],
            loaded.Value.Select(tool => tool.Definition.Path));
    }

    [Fact(DisplayName = "加载接受配置的模板项")]
    public void LoadAcceptsConfiguredTemplateItems()
    {
        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded = Load("""
            {
              "Tools": [
                {
                  "Name": "RunCurl",
                  "Template": ["curl", "-f", { "Text": "--app={token}", "When": { "Parameter": "token", "Is": "Given" } }],
                  "Parameters": [ { "Name": "token" } ]
                }
              ]
            }
            """);
        Assert.False(loaded.IsError);

        Assert.Equal("curl -f --app={token} [token=Given]", loaded.Value[0].Configuration);
    }

    [Fact(DisplayName = "加载接受不区分大小写的模板项字段名")]
    public void LoadAcceptsCaseInsensitiveTemplateItemFieldNames()
    {
        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded = Load("""
            {
              "Tools": [
                {
                  "Name": "A",
                  "Template": [ { "text": "--{p}", "when": { "parameter": "p", "is": "Given" } } ],
                  "Parameters": [ { "Name": "p" } ]
                }
              ]
            }
            """);

        Assert.False(loaded.IsError);
        Assert.Equal("--{p} [p=Given]", loaded.Value[0].Configuration);
    }

    [Fact(DisplayName = "加载接受内嵌列表参数")]
    public void LoadAcceptsEmbeddedListParameter()
    {
        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded = Load("""
            {
              "Tools": [
                {
                  "Name": "RunDiff",
                  "Template": ["git", "diff", "--", ".", ":(exclude){excludePaths}"],
                  "Parameters": [ { "Name": "excludePaths", "List": true, "Path": true } ]
                }
              ]
            }
            """);

        Assert.False(loaded.IsError);
        Assert.Equal("git diff -- . :(exclude){excludePaths}", loaded.Value[0].Configuration);
    }

    [Fact(DisplayName = "加载接受关联选项之后的值")]
    public void LoadAcceptsValueAfterLinkedOption()
    {
        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded = Load("""
            {
              "Tools": [
                {
                  "Name": "RunCommit",
                  "Template": ["git", "commit", { "Text": "-m", "When": { "Parameter": "message", "Is": "Given" } }, "{message}"],
                  "Parameters": [ { "Name": "message", "Required": true } ]
                }
              ]
            }
            """);

        Assert.False(loaded.IsError);
        Assert.True(Required(loaded.Value[0], "message"));
    }

    [Fact(DisplayName = "加载接受允许前导短横线的参数")]
    public void LoadAcceptsParameterAllowingLeadingDash()
    {
        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded = Load("""
            {
              "Tools": [
                {
                  "Name": "Run",
                  "Template": ["cmd", "{value}"],
                  "Parameters": [ { "Name": "value", "AllowLeadingDash": true } ]
                }
              ]
            }
            """);

        Assert.False(loaded.IsError);
        Assert.Equal("string", Property(loaded.Value[0], "value").GetProperty("type").GetString());
    }

    [Fact(DisplayName = "加载接受关联布尔与列表参数的固定文本项")]
    public void LoadAcceptsFixedTextItemsLinkedToFlagAndListParameters()
    {
        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded = Load("""
            {
              "Tools": [
                {
                  "Name": "RunDiff",
                  "Template": ["git", "diff", { "Text": "--staged", "When": { "Parameter": "staged", "Flag": true } }, "--", { "Text": "--", "When": { "Parameter": "files", "Is": "Given" } }, "{files}"],
                  "Parameters": [
                    { "Name": "staged", "Flag": true, "Default": false },
                    { "Name": "files", "List": true }
                  ]
                }
              ]
            }
            """);

        Assert.False(loaded.IsError);
        Assert.Equal("git diff --staged [staged=True] -- -- [files=Given] {files}", loaded.Value[0].Configuration);
        Assert.Equal("boolean", Property(loaded.Value[0], "staged").GetProperty("type").GetString());
        Assert.Equal("array", Property(loaded.Value[0], "files").GetProperty("type").GetString());
    }

    [Fact(DisplayName = "加载接受组合条件并给出条件摘要")]
    public void LoadAcceptsCombinedConditionsAndSummarizesThem()
    {
        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded = Load("""
            {
              "Tools": [
                {
                  "Name": "A",
                  "Template": [
                    "cmd",
                    { "Text": "--both", "When": { "All": [
                      { "Parameter": "staged", "Flag": true },
                      { "Parameter": "force", "Flag": false }
                    ] } },
                    { "Text": "--fallback", "When": { "Not": { "Parameter": "staged", "Flag": true } } }
                  ],
                  "Parameters": [
                    { "Name": "staged", "Flag": true, "Default": false },
                    { "Name": "force", "Flag": true, "Default": false }
                  ]
                }
              ]
            }
            """);

        Assert.False(loaded.IsError);
        Assert.Equal(
            "cmd --both [All(staged=True,force=False)] --fallback [Not(staged=True)]",
            loaded.Value[0].Configuration);
    }

    [Fact(DisplayName = "加载接受带访问列表的路径参数")]
    public void LoadAcceptsPathParameterWithAccessLists()
    {
        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded = Load("""
            {
              "Tools": [
                {
                  "Name": "RunDiff",
                  "Template": ["git", "diff", "--", "{paths}"],
                  "Parameters": [
                    { "Name": "paths", "List": true, "Path": true, "Allow": ["src", "docs"], "Deny": ["src/secret"] }
                  ]
                }
              ]
            }
            """);

        Assert.False(loaded.IsError);
        Assert.Equal("array", Property(loaded.Value[0], "paths").GetProperty("type").GetString());

        ToolFunction tool = loaded.Value[0].Create(EmptyBinding());
        ErrorOr<ToolPayload> denied = tool.Invoke(new ToolCallArguments(new Dictionary<string, object?> { ["paths"] = SecretPaths }));

        denied.AssertErrorCode(ToolErrorCodes.Path);
        Assert.Contains("黑名单", denied.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "加载接受不带访问列表的路径参数")]
    public void LoadAcceptsPathParameterWithoutAccessLists()
    {
        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded = Load("""
            {
              "Tools": [
                { "Name": "A", "Template": ["git", "diff", "{path}"], "Parameters": [ { "Name": "path", "Path": true } ] }
              ]
            }
            """);

        Assert.False(loaded.IsError);
    }

    [Fact(DisplayName = "加载把工作路径占位符加入路径变量")]
    public void LoadAddsDirectoryPlaceholdersToThePathVariables()
    {
        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded = Load("""
            {
              "Tools": [
                { "Name": "A", "Template": ["x"], "WorkingPath": "{root}/src" }
              ]
            }
            """);

        Assert.False(loaded.IsError);
        Assert.Equal(["root"], loaded.Value[0].Definition.PathVariables);
    }

    [Fact(DisplayName = "加载接受声明的工作路径变量且只保留一次")]
    public void LoadAcceptsADeclaredDirectoryVariableAndKeepsItOnce()
    {
        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded = Load("""
            {
              "Tools": [
                { "Name": "A", "Template": ["x"], "Variables": ["root"], "WorkingPath": "{root}/src" }
              ]
            }
            """);

        Assert.False(loaded.IsError);
        Assert.Equal(["root"], loaded.Value[0].Definition.PathVariables);
    }

    [Fact(DisplayName = "加载接受工作路径内的路径参数")]
    public void LoadAcceptsPathParameterWithExecutionDirectoryInsideWorkDirectory()
    {
        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded = Load("""
            {
              "Tools": [
                {
                  "Name": "A",
                  "WorkingPath": "src",
                  "Template": ["git", "diff", "{path}"],
                  "Parameters": [ { "Name": "path", "Path": true } ]
                }
              ]
            }
            """);

        Assert.False(loaded.IsError);
    }

    [Theory(DisplayName = "加载拒绝不合法的工具定义并给出错误码")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x"], "Parameters": [ { "Name": "p", "Flag": true, "Default": false, "Path": true } ] } ] }""", "不能同时是布尔与路径", "A", Label = "不能同时是布尔与路径")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x", "{p}"], "Parameters": [ { "Name": "p", "Allow": ["src"] } ] } ] }""", "不是路径参数", "A", Label = "不是路径参数")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x", "{p}"], "Parameters": [ { "Name": "p", "Path": true, "Allow": [""] } ] } ] }""", "Allow 条目不能为空", "A", Label = "Allow 条目不能为空")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x", "{p}"], "Parameters": [ { "Name": "p", "Path": true, "Deny": ["../outside"] } ] } ] }""", "不能含 ..", "A", Label = "不能含 ..")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x", "{p}"], "Parameters": [ { "Name": "p", "Path": true, "Allow": ["bad\u0000dir"] } ] } ] }""", "无法解析为路径", "A", Label = "无法解析为路径")]
    [InlineData("""{ "Tools": [ { "Name": "A", "WorkingPath": "   ", "Template": ["x", "{p}"], "Parameters": [ { "Name": "p", "Path": true } ] } ] }""", "WorkingPath 不能是空白", "A", Label = "WorkingPath 不能是空白")]
    [InlineData("""{ "Tools": [ { "Name": "A", "WorkingPath": "{p}/src", "Template": ["x"], "Parameters": [ { "Name": "p" } ] } ] }""", "路径变量 p 与参数同名", "A", Label = "路径变量 p 与参数同名")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x", "{missing}"] } ] }""", "没有对应的参数或路径变量声明", "A", Label = "没有对应的参数或路径变量声明")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x"], "Variables": ["extra"] } ] }""", "没有被模板或 WorkingPath 引用", "A", Label = "没有被模板或 WorkingPath 引用")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x", "{p}"], "WorkingPath": "{p}/src", "Parameters": [ { "Name": "p" } ] } ] }""", "路径变量 p 与参数同名", "A", Label = "路径变量 p 与参数同名")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x"], "Parameters": [ { "Name": "p" } ] } ] }""", "没有出现在模板里", "A", Label = "没有出现在模板里")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x", { "Text": "--flag", "When": { "Parameter": "flag", "Flag": true } }], "Parameters": [ { "Name": "flag", "Flag": true, "Default": false, "AllowLeadingDash": true } ] } ] }""", "不取文本值，不能允许 - 开头的实参", "A", Label = "不能允许 - 开头的实参")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x", "{p}"], "Parameters": [ { "Name": "p", "Path": true, "AllowLeadingDash": true } ] } ] }""", "路径参数 p 不能允许以 - 开头的实参", "A", Label = "是路径参数")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": [ { "Text": "x", "When": { "Parameter": "p", "Is": "Given" }, "Positional": true } ], "Parameters": [ { "Name": "p" } ] } ] }""", "未知字段", "A", Label = "未知字段")]
    [InlineData("""{ "Tools": [ { "Name": "", "Template": ["x"] } ] }""", "工具名不能为空", "(未命名)", Label = "工具名不能为空")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x", "{p}"], "Parameters": [ { "Name": "p" }, { "Name": "p" } ] } ] }""", "参数名 p 重复", "A", Label = "参数名 p 重复")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x"], "TimeoutSeconds": 0 } ] }""", "TimeoutSeconds 必须是正整数", "A", Label = "TimeoutSeconds 必须是正整数")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x"], "TimeoutSeconds": 2147484 } ] }""", "TimeoutSeconds 不能超过", "A", Label = "TimeoutSeconds 不能超过")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": [] } ] }""", "模板不能为空", "A", Label = "模板不能为空")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["  "] } ] }""", "模板项不能为空字符串", "A", Label = "模板项不能为空字符串")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x", "  "] } ] }""", "模板项不能为空字符串", "A", Label = "模板项不能为空字符串")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x"] }, { "Name": "A", "Template": ["y"] } ] }""", "路径重复", "A", Label = "路径重复")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x", null] } ] }""", "模板项不能是 null", "A", Label = "模板项不能是 null")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x"], "Parameters": [null] } ] }""", "参数条目是 null", "A", Label = "参数条目是 null")]
    [InlineData("""{ "Tools": [ null ] }""", "工具条目是 null", "(未命名)", Label = "工具条目是 null")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": [ { "Text": "x" } ] } ] }""", "必须给出 When", "A", Label = "必须给出 When")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": [ { "When": { "Parameter": "p", "Is": "Given" } } ], "Parameters": [ { "Name": "p" } ] } ] }""", "Text", "A", Label = "Text")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": [ { "Text": "x", "When": { "Parameter": "p", "Is": "Given" }, "Extra": "y" } ], "Parameters": [ { "Name": "p" } ] } ] }""", "未知字段", "A", Label = "未知字段")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": [ { "Text": "x", "When": { "Parameter": "missing", "Is": "Given" } } ] } ] }""", "未声明的参数", "A", Label = "未声明的参数")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": [ { "Text": "{staged}", "When": { "Parameter": "staged", "Flag": true } } ], "Parameters": [ { "Name": "staged", "Flag": true, "Default": false } ] } ] }""", "不能写成占位符", "A", Label = "不能写成占位符")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x", "{staged}"], "Parameters": [ { "Name": "staged", "Flag": true, "Default": false } ] } ] }""", "没有被任何模板项的出现条件引用", "A", Label = "布尔参数未被条件引用")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x", { "Text": "--staged", "When": { "Parameter": "staged", "Flag": true } }], "Parameters": [ { "Name": "staged", "Flag": true, "Default": false, "List": true } ] } ] }""", "不能同时是布尔与列表", "A", Label = "不能同时是布尔与列表")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x", { "Text": "--staged", "When": { "Parameter": "staged", "Flag": true } }], "Parameters": [ { "Name": "staged", "Flag": true, "Default": false, "Required": true } ] } ] }""", "不能是必填参数", "A", Label = "不能是必填参数")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": [ { "Text": "x", "When": { "Parameter": "p", "Is": "Maybe" } } ], "Parameters": [ { "Name": "p" } ] } ] }""", "Is Maybe 无效", "A", Label = "条件状态无效")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": [ { "Text": "x", "When": { "All": [] } } ] } ] }""", "All 不能为空", "A", Label = "All 不能为空")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": [ { "Text": "x", "When": { "Parameter": "p" } } ], "Parameters": [ { "Name": "p" } ] } ] }""", "必须同时给出 Parameter 与 Is", "A", Label = "缺少 Is")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": [ { "Text": "x", "When": { "Parameter": "p", "Is": "Given", "Extra": 1 } } ], "Parameters": [ { "Name": "p" } ] } ] }""", "未知字段 Extra", "A", Label = "条件未知字段")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": [ { "Text": "x", "When": { "Not": 1 } } ] } ] }""", "出现条件必须是对象", "A", Label = "Not 不是对象")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": [ { "Text": "x", "When": { "Parameter": "p", "Flag": true } } ], "Parameters": [ { "Name": "p" } ] } ] }""", "不是布尔参数，不能判断真假", "A", Label = "非布尔参数判断真假")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": [ { "Text": "x", "When": { "Parameter": "p", "Is": "True" } } ], "Parameters": [ { "Name": "p", "Flag": true, "Default": false } ] } ] }""", "Is True 无效", "A", Label = "Is 不接受布尔状态")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": [ { "Text": "x", "When": { "Parameter": "p", "Flag": "true" } } ], "Parameters": [ { "Name": "p", "Flag": true, "Default": false } ] } ] }""", "Flag 必须是 true 或 false", "A", Label = "Flag 不是布尔")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": [ { "Text": "x", "When": { "Parameter": "p", "Is": "Given", "Flag": true } } ], "Parameters": [ { "Name": "p", "Flag": true, "Default": false } ] } ] }""", "不能同时给出 Is 与 Flag", "A", Label = "Is 与 Flag 同时给出")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x"], "Parameters": [ { "Name": "p", "Flag": true } ] } ] }""", "必须给出默认值", "A", Label = "布尔缺少 Default")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": ["x"], "Parameters": [ { "Name": "p", "Default": true } ] } ] }""", "不是布尔参数，不能配置默认值", "A", Label = "非布尔配置 Default")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Template": [ 3 ] } ] }""", "必须是字符串或", "A", Label = "必须是字符串或")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Group": "/git", "Template": ["x"] } ] }""", "不能以 / 开头或结尾", "A", Label = "不能以 / 开头或结尾")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Group": "git/", "Template": ["x"] } ] }""", "段不能为空", "A", Label = "段不能为空")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Group": "git//x", "Template": ["x"] } ] }""", "段不能为空", "A", Label = "段不能为空")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Group": "gi t", "Template": ["x"] } ] }""", "只能写字母、数字、下划线与连字符", "A", Label = "只能写字母、数字、下划线与连字符")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Group": "a{b}", "Template": ["x"] } ] }""", "只能写字母、数字、下划线与连字符", "A", Label = "只能写字母、数字、下划线与连字符")]
    [InlineData("""{ "Tools": [ { "Name": "运行", "Template": ["x"] } ] }""", "只能写字母、数字、下划线与连字符", "运行", Label = "只能写字母、数字、下划线与连字符")]
    [InlineData("""{ "Tools": [ { "Name": "A", "Group": " ", "Template": ["x"] } ] }""", "只能写字母、数字、下划线与连字符", "A", Label = "只能写字母、数字、下划线与连字符")]
    public void LoadRejectsInvalidDefinitions(string json, string expected, string tool)
    {
        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded = Load(json);

        Assert.True(loaded.IsError);
        Assert.All(loaded.ErrorsOrEmptyList, error =>
        {
            Assert.Equal(ErrorCodes.ToolInvalid, error.Code);
            Assert.Equal(ErrorLocation.CommandTool(tool), ErrorLocation.Of(error));
        });
        AssertErrorsContainAtShown(
            loaded.ErrorsOrEmptyList,
            ErrorCodes.ToolInvalid,
            ErrorLocation.CommandTool(tool),
            expected);
    }

    [Fact(DisplayName = "加载拒绝空工具列表且不崩溃")]
    public void LoadRejectsNullToolsListWithoutCrashing()
    {
        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded = Load("""{ "Tools": null }""");

        Assert.False(loaded.IsError);
        Assert.Empty(loaded.Value);
    }

    /// <summary>把 json 当成 tools.json 的内容解释，工作目录取临时路径。</summary>
    /// <summary>取工具输入 schema 的参数属性。</summary>
    private static JsonElement Property(ConfiguredTool tool, string name) =>
        tool.Definition.InputSchema.Json.GetProperty("properties").GetProperty(name);

    /// <summary>参数是否必填。</summary>
    private static bool Required(ConfiguredTool tool, string name) =>
        tool.Definition.InputSchema.Json.TryGetProperty("required", out JsonElement required)
        && required.EnumerateArray().Any(item => item.GetString() == name);

    private ErrorOr<IReadOnlyList<ConfiguredTool>> Load(string json)
    {
        ErrorOr<ToolConfigContent> content = _format.Read(
            new ToolConfigDocument("tools.json", "tools.json", json),
            new ToolConfigContext(FixedTestRoot.Of("command-tool-config-format-tests")));

        if (content.IsError)
        {
            return content.ErrorsOrEmptyList;
        }

        return new List<ConfiguredTool>(content.Value.Tools);
    }

    private static ToolBinding EmptyBinding() =>
        new(new EmptyPortAccess(), new Dictionary<string, ExecutionPortName>());

    private sealed class EmptyPortAccess : IExecutionPortAccess
    {
        public IReadOnlyList<ExecutionOutputPort> Outputs => [];

        public string? Text(ExecutionPortName port) => null;
    }
}
