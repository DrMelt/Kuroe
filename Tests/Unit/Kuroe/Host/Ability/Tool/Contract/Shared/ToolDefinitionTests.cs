using System.Text.Json;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Host.Ability.Tool.Parameters.Shared;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Tests;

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
        ToolParameter project = ToolParameterFactory.Text(new ToolName("project"), "项目");
        ToolParameter solution = ToolParameterFactory.Text(new ToolName("solution"), "解决方案");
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
        ToolParameter project = ToolParameterFactory.Text(new ToolName("project"), "项目");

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
