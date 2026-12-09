using System.Text.Json;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Tests;

/// <summary>工具声明：定义承载路径、说明、参数、返回 schema 与调用体，路径的末段是函数名。</summary>
public sealed class ToolDefinitionTests
{
    [Fact(DisplayName = "工具定义暴露其声明")]
    public void ToolDefinition_exposes_its_declaration()
    {
        ToolDefinition definition = new(new ToolPath("GetTime"), "取时间", [])
        {
            ReturnSchema = TextSchema,
        };
        ToolFunction function = definition.BindData(_ => Text("现在"));

        Assert.Equal(new ToolPath("GetTime"), function.Definition.Path);
        Assert.Equal(new ToolName("GetTime"), function.Definition.Path.Name);
        Assert.Equal("取时间", function.Definition.Description);
        Assert.Empty(function.Definition.Parameters);
        Assert.Equal("现在", function.Invoke(new ToolArguments(new Dictionary<string, object?>())).Value.Data.GetProperty("text").GetString());
    }

    [Fact(DisplayName = "参数组声明互斥选项")]
    public void Parameter_groups_declare_the_exclusive_choices()
    {
        ToolParameter project = new(new ToolName("project"), "项目", Path: true);
        ToolParameter solution = new(new ToolName("solution"), "解决方案", Path: true);
        ToolDefinition definition = new(
            new ToolPath("Test"),
            "测试",
            [project, solution],
            Groups: [new ToolParameterGroup([project.Name, solution.Name])])
        {
            ReturnSchema = ToolReturnSchema.Empty,
        };

        ToolParameterGroup group = Assert.Single(definition.ParameterGroups);

        Assert.Equal([project.Name, solution.Name], group.Parameters);
        Assert.Null(group.InvalidReason(definition.Parameters));
    }

    [Fact(DisplayName = "绑定拒绝含重复或未声明参数的组")]
    public void Bind_rejects_groups_with_duplicates_or_undeclared_parameters()
    {
        ToolParameter project = new(new ToolName("project"), "项目");

        Assert.Contains(
            "含重复参数 project。",
            Assert.Throws<InvalidOperationException>(() => new ToolDefinition(
                    new ToolPath("Test"),
                    "测试",
                    [project],
                    Groups: [new ToolParameterGroup([project.Name, project.Name])])
            {
                ReturnSchema = ToolReturnSchema.Empty,
            }
                .BindData(_ => ToolPayload.Empty)).Message,
            StringComparison.Ordinal);
        Assert.Contains(
            "含未声明的参数 solution。",
            Assert.Throws<InvalidOperationException>(() => new ToolDefinition(
                    new ToolPath("Test"),
                    "测试",
                    [project],
                    Groups: [new ToolParameterGroup([new ToolName("solution")])])
            {
                ReturnSchema = ToolReturnSchema.Empty,
            }
                .BindData(_ => ToolPayload.Empty)).Message,
            StringComparison.Ordinal);
    }

    [Fact(DisplayName = "绑定拒绝同时是布尔与列表的参数")]
    public void BindData_rejects_a_parameter_that_is_both_flag_and_list()
    {
        ToolDefinition definition = new(
            new ToolPath("Test"),
            "测试",
            [new ToolParameter(new ToolName("values"), "值", Flag: true, List: true, DefaultFlag: false)])
        {
            ReturnSchema = ToolReturnSchema.Empty,
        };

        Assert.Contains(
            "不能同时是布尔与列表。",
            Assert.Throws<InvalidOperationException>(() => definition.BindData(_ => ToolPayload.Empty)).Message,
            StringComparison.Ordinal);
    }

    [Fact(DisplayName = "绑定拒绝没有默认值的布尔参数")]
    public void BindData_rejects_a_flag_without_default()
    {
        ToolDefinition definition = new(
            new ToolPath("Test"),
            "测试",
            [new ToolParameter(new ToolName("staged"), "开关", Flag: true)])
        {
            ReturnSchema = ToolReturnSchema.Empty,
        };

        Assert.Contains(
            "布尔参数 staged 必须给出默认值。",
            Assert.Throws<InvalidOperationException>(() => definition.BindData(_ => ToolPayload.Empty)).Message,
            StringComparison.Ordinal);
    }

    [Fact(DisplayName = "绑定拒绝非布尔参数的默认值")]
    public void BindData_rejects_a_default_on_a_non_flag_parameter()
    {
        ToolDefinition definition = new(
            new ToolPath("Test"),
            "测试",
            [new ToolParameter(new ToolName("text"), "文本", DefaultFlag: false)])
        {
            ReturnSchema = ToolReturnSchema.Empty,
        };

        Assert.Contains(
            "参数 text 不是布尔参数，不能配置默认值。",
            Assert.Throws<InvalidOperationException>(() => definition.BindData(_ => ToolPayload.Empty)).Message,
            StringComparison.Ordinal);
    }

    [Fact(DisplayName = "绑定拒绝布尔必填参数")]
    public void BindData_rejects_a_required_flag()
    {
        ToolDefinition definition = new(
            new ToolPath("Test"),
            "测试",
            [new ToolParameter(new ToolName("staged"), "开关", Flag: true, Required: true, DefaultFlag: false)])
        {
            ReturnSchema = ToolReturnSchema.Empty,
        };

        Assert.Contains(
            "不能是必填参数。",
            Assert.Throws<InvalidOperationException>(() => definition.BindData(_ => ToolPayload.Empty)).Message,
            StringComparison.Ordinal);
    }

    [Fact(DisplayName = "绑定拒绝布尔参数允许前导短横线")]
    public void BindData_rejects_a_flag_with_allow_leading_dash()
    {
        ToolDefinition definition = new(
            new ToolPath("Test"),
            "测试",
            [new ToolParameter(new ToolName("staged"), "开关", Flag: true, DefaultFlag: false, AllowLeadingDash: true)])
        {
            ReturnSchema = ToolReturnSchema.Empty,
        };

        Assert.Contains(
            "不能允许 - 开头的实参。",
            Assert.Throws<InvalidOperationException>(() => definition.BindData(_ => ToolPayload.Empty)).Message,
            StringComparison.Ordinal);
    }

    [Fact(DisplayName = "绑定拒绝非标量参数的 Schema")]
    public void BindData_rejects_schema_on_a_non_scalar_parameter()
    {
        using JsonDocument schema = JsonDocument.Parse("""{ "type": "array", "items": { "type": "string" } }""");
        ToolDefinition definition = new(
            new ToolPath("Test"),
            "测试",
            [new ToolParameter(
                new ToolName("items"),
                "条目",
                List: true,
                Schema: schema.RootElement.Clone())])
        {
            ReturnSchema = ToolReturnSchema.Empty,
        };

        Assert.Contains(
            "配置了 Schema，不能同时是布尔、列表或路径参数。",
            Assert.Throws<InvalidOperationException>(() => definition.BindData(_ => ToolPayload.Empty)).Message,
            StringComparison.Ordinal);
    }

    [Fact(DisplayName = "绑定要求返回 schema")]
    public void BindData_requires_return_schema()
    {
        ToolDefinition definition = new(new ToolPath("Test"), "测试", [])
        {
            ReturnSchema = default,
        };

        Assert.Contains(
            "没有返回 schema。",
            Assert.Throws<InvalidOperationException>(() => definition.BindData(_ => ToolPayload.Empty)).Message,
            StringComparison.Ordinal);
    }

    [Fact(DisplayName = "工具定义路径就是声明的身份")]
    public void ToolDefinition_path_is_the_declared_identity()
    {
        ToolDefinition grouped = new(new ToolPath("file/ReadFile"), "读文件", [])
        {
            ReturnSchema = ToolReturnSchema.Empty,
        };

        ToolDefinition regrouped = grouped with { Path = new ToolPath("source/ReadFile") };

        Assert.Equal(new ToolName("ReadFile"), grouped.Path.Name);
        Assert.Equal(new ToolPath("source/ReadFile"), regrouped.Path);
    }

    private static readonly JsonElement TextSchema = ToolReturnSchema.Of(
        JsonSerializer.SerializeToElement(new
        {
            type = "object",
            properties = new { text = new { type = "string" } },
            required = new[] { "text" },
            additionalProperties = false,
        }));

    private static ToolPayload Text(string value) => TestPayloads.Text(value);
}
