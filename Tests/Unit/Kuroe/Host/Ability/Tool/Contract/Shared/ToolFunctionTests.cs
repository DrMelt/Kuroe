using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Host.Ability.Tool.Parameters.Shared;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Tests;

/// <summary>工具函数的路径参数校验：调用体执行前完成解析、边界与准入判断。</summary>
public sealed class ToolFunctionTests
{
    [Fact(DisplayName = "范围之外的路径在调用前被拒绝")]
    public void Path_outside_scope_is_rejected_before_invoking()
    {
        string root = Root();
        bool called = false;
        ToolFunction function = Definition(RequiredPath())
            .BindData(_ =>
            {
                called = true;

                return Text("已写入");
            }, new ToolPathScope(root, root, "工作目录"));

        ErrorOr<ToolPayload> result = function.Invoke(Given(("path", Path.Combine("..", "escape.txt"))));

        Assert.True(result.IsError);
        Assert.Contains("不在工作目录内", result.FirstError.Description, StringComparison.Ordinal);
        Assert.False(called);
    }

    [Fact(DisplayName = "缺少必填路径被拒绝")]
    public void Missing_required_path_is_rejected()
    {
        string root = Root();
        ToolFunction function = Definition(RequiredPath())
            .BindData(_ => Text("已写入"), new ToolPathScope(root, root, "工作目录"));

        ErrorOr<ToolPayload> result = function.Invoke(Given());

        Assert.True(result.IsError);
        Assert.Equal("缺少参数 path。", result.FirstError.Description);
    }

    [Fact(DisplayName = "缺少必填标量被拒绝")]
    public void Missing_required_scalar_is_rejected()
    {
        ToolFunction function = new ToolDefinition(
            new ToolPath("Test"),
            "测试",
            [ToolParameterFactory.Text(new ToolName("text"), "文本", required: true)])
        {
            ReturnSchema = TextSchema,
        }
        .BindData(_ => Text("已运行"));

        ErrorOr<ToolPayload> result = function.Invoke(Given());

        Assert.True(result.IsError);
        Assert.Equal("缺少参数 text。", result.FirstError.Description);
    }

    [Fact(DisplayName = "必填列表为空被拒绝")]
    public void Empty_required_list_is_rejected()
    {
        ToolFunction function = new ToolDefinition(
            new ToolPath("Test"),
            "测试",
            [ToolParameterFactory.TextList(new ToolName("items"), "条目", required: true)])
        {
            ReturnSchema = TextSchema,
        }
        .BindData(_ => Text("已运行"));

        ErrorOr<ToolPayload> result = function.Invoke(Given(("items", Array.Empty<string>())));

        Assert.True(result.IsError);
        Assert.Equal("缺少参数 items。", result.FirstError.Description);
    }

    [Fact(DisplayName = "空路径被拒绝")]
    public void Empty_path_is_rejected()
    {
        string root = Root();
        ToolFunction function = Definition(RequiredPath())
            .BindData(_ => Text("已写入"), new ToolPathScope(root, root, "工作目录"));

        ErrorOr<ToolPayload> result = function.Invoke(Given(("path", "  ")));

        Assert.True(result.IsError);
        Assert.Equal("路径参数 path 不能为空。", result.FirstError.Description);
    }

    [Fact(DisplayName = "路径魔法在调用前被拒绝")]
    public void Pathspec_magic_is_rejected_before_invoking()
    {
        string root = Root();
        bool called = false;
        ToolFunction function = Definition(RequiredPath())
            .BindData(_ =>
            {
                called = true;

                return Text("已写入");
            }, new ToolPathScope(root, root, "工作目录"));

        ErrorOr<ToolPayload> result = function.Invoke(Given(("path", ":(top)Source")));

        Assert.True(result.IsError);
        Assert.Equal("路径参数 path 不能以 : 开头。", result.FirstError.Description);
        Assert.False(called);
    }

    [Fact(DisplayName = "可选路径缺失仍调用主体")]
    public void Optional_path_absent_invokes_body()
    {
        string root = Root();
        bool called = false;
        ToolFunction function = new ToolDefinition(
                new ToolPath("List"),
                "列出",
                [ToolParameterFactory.Text(new ToolName("path"), "路径")],
                PathPolicy: new([new ToolPathRule(new ToolName("path"), Access: null)]))
        {
            ReturnSchema = TextSchema,
        }
            .BindData(_ =>
            {
                called = true;

                return Text("已列出");
            }, new ToolPathScope(root, root, "工作目录"));

        ErrorOr<ToolPayload> result = function.Invoke(Given());

        Assert.False(result.IsError);
        Assert.Equal("已列出", result.Value.Data.GetProperty("text").GetString());
        Assert.True(called);
    }

    [Fact(DisplayName = "调用体收到布尔默认值")]
    public void Invoke_passes_the_flag_default_to_the_body()
    {
        ToolParameter staged = ToolParameterFactory.Flag(new ToolName("staged"), "开关", defaultFlag: true);
        ToolDefinition definition = new(new ToolPath("Test"), "测试", [staged])
        {
            ReturnSchema = TextSchema,
        };
        ToolFunction function = definition.BindData(arguments =>
            Text(arguments.Flag(new ToolName("staged")) == true ? "开" : "关"));

        ErrorOr<ToolPayload> result = function.Invoke(Given());

        Assert.False(result.IsError);
        Assert.Equal("开", result.Value.Data.GetProperty("text").GetString());
    }

    private static readonly string[] stringArray = ["src/a", ".."];

    [Fact(DisplayName = "路径列表项超出范围拒绝整个调用")]
    public void Path_list_item_outside_scope_rejects_whole_call()
    {
        string root = Root();
        bool called = false;
        ToolFunction function = new ToolDefinition(
                new ToolPath("Read"),
                "读取",
                [ToolParameterFactory.TextList(new ToolName("paths"), "路径列表", required: true)],
                PathPolicy: new([new ToolPathRule(new ToolName("paths"), Access: null)]))
        {
            ReturnSchema = TextSchema,
        }
            .BindData(_ =>
            {
                called = true;

                return Text("已读取");
            }, new ToolPathScope(root, root, "工作目录"));

        ErrorOr<ToolPayload> result = function.Invoke(Given(("paths", stringArray)));

        Assert.True(result.IsError);
        Assert.Contains("不在工作目录内", result.FirstError.Description, StringComparison.Ordinal);
        Assert.False(called);
    }

    [Fact(DisplayName = "互斥组多于一个参数在调用前被拒绝")]
    public void Exclusive_group_rejects_more_than_one_parameter_before_invoking()
    {
        string root = Root();
        bool called = false;
        ToolFunction function = Grouped()
            .BindData(_ =>
            {
                called = true;

                return Text("已运行");
            }, new ToolPathScope(root, root, "工作目录"));

        ErrorOr<ToolPayload> both = function.Invoke(Given(("project", "a.csproj"), ("solution", "a.slnx")));

        Assert.True(both.IsError);
        Assert.Equal("参数 project、solution 只能给出一个。", both.FirstError.Description);
        Assert.False(called);

        ErrorOr<ToolPayload> solution = function.Invoke(Given(("solution", "a.slnx")));

        Assert.False(solution.IsError);
        Assert.True(called);
    }

    /// <summary>项目与解决方案二选一的定义。</summary>
    private static ToolDefinition Grouped()
    {
        ToolParameter project = ToolParameterFactory.Text(new ToolName("project"), "项目");
        ToolParameter solution = ToolParameterFactory.Text(new ToolName("solution"), "解决方案");

        return new ToolDefinition(
            new ToolPath("Test"),
            "测试",
            [project, solution],
            Groups: [new ToolParameterGroup([project.Name, solution.Name])])
        {
            ReturnSchema = TextSchema,
        };
    }

    [Fact(DisplayName = "绑定拒绝没有范围的路径参数")]
    public void Bind_rejects_path_parameter_without_scope()
    {
        ToolDefinition definition = Definition(RequiredPath());

        Assert.Throws<InvalidOperationException>(() => definition.BindData(_ => Text("已写入")));
    }

    private static readonly ToolReturnSchema TextSchema = ToolReturnSchema.Of(
        ToolDataSchema.FromJson(JsonSerializer.SerializeToElement(new
        {
            type = "object",
            properties = new { text = new { type = "string" } },
            required = new[] { "text" },
            additionalProperties = false,
        })));

    /// <summary>文本数据对象。</summary>
    private static ToolPayload Text(string value) => TestPayloads.Text(value);

    /// <summary>声明一个必填路径参数的定义。</summary>
    private static ToolDefinition Definition(ToolParameter parameter) =>
        new(
            new ToolPath("Write"),
            "写入",
            [parameter],
            PathPolicy: new([new ToolPathRule(parameter.Name, Access: null)]))
        {
            ReturnSchema = TextSchema,
        };

    /// <summary>必填路径参数。</summary>
    private static ToolParameter RequiredPath() =>
        ToolParameterFactory.Text(new ToolName("path"), "路径", required: true);

    /// <summary>一次调用的实参。</summary>
    private static ToolArguments Given(params (string Name, object? Value)[] values) =>
        new(values.ToDictionary(value => value.Name, value => value.Value));

    /// <summary>临时测试根目录，路径不需要实际存在。</summary>
    private static string Root() => Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
}