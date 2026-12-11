using ErrorOr;
using Kuroe.Host.Platform;
using Kuroe.Kernel.Execution.Shared.Ports;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Contract.Tests;

/// <summary>工具工作路径的解析：模板展开、路径变量取值与工作区边界。</summary>
public sealed class WorkingPathResolverTests
{
    [Fact(DisplayName = "模板缺省时取根变量的值")]
    public void Empty_template_takes_the_root_variable()
    {
        string workspace = Workspace();
        string task = Path.Combine(workspace, "task");

        ErrorOr<WorkingPathResolution> resolved = WorkingPathResolver.Resolve(
            Binding(workspace, (PathVariables.RootName, task)),
            null,
            [PathVariables.RootName]);

        Assert.False(resolved.IsError);
        Assert.Equal(task, resolved.Value.Path.Value);
        Assert.Equal(task, resolved.Value.Variables[PathVariables.RootName].Value);
    }

    [Fact(DisplayName = "空白模板按缺省处理")]
    public void Blank_template_takes_the_root_variable()
    {
        string workspace = Workspace();

        ErrorOr<WorkingPathResolution> resolved = WorkingPathResolver.Resolve(
            Binding(workspace, (PathVariables.RootName, workspace)),
            "   ",
            [PathVariables.RootName]);

        Assert.False(resolved.IsError);
        Assert.Equal(workspace, resolved.Value.Path.Value);
    }

    [Fact(DisplayName = "模板的相对路径按根变量解析")]
    public void Relative_template_resolves_against_the_root_variable()
    {
        string workspace = Workspace();
        string task = Path.Combine(workspace, "task");

        ErrorOr<WorkingPathResolution> resolved = WorkingPathResolver.Resolve(
            Binding(workspace, (PathVariables.RootName, task)),
            "src",
            [PathVariables.RootName]);

        Assert.False(resolved.IsError);
        Assert.Equal(Path.Combine(task, "src"), resolved.Value.Path.Value);
    }

    [Fact(DisplayName = "模板按根变量名展开绝对路径")]
    public void Template_expands_the_root_placeholder()
    {
        string workspace = Workspace();
        string task = Path.Combine(workspace, "task");

        ErrorOr<WorkingPathResolution> resolved = WorkingPathResolver.Resolve(
            Binding(workspace, (PathVariables.RootName, task)),
            "{root}/src",
            [PathVariables.RootName]);

        Assert.False(resolved.IsError);
        Assert.Equal(Path.Combine(task, "src"), resolved.Value.Path.Value);
    }

    [Fact(DisplayName = "模板可以引用其他路径变量")]
    public void Template_can_reference_another_path_variable()
    {
        string workspace = Workspace();
        string project = Path.Combine(workspace, "project");

        ErrorOr<WorkingPathResolution> resolved = WorkingPathResolver.Resolve(
            Binding(workspace, (PathVariables.RootName, workspace), ("目标", project)),
            "{目标}/src",
            [PathVariables.RootName, "目标"]);

        Assert.False(resolved.IsError);
        Assert.Equal(Path.Combine(project, "src"), resolved.Value.Path.Value);
    }

    [Fact(DisplayName = "模板含未映射变量时拒绝")]
    public void Template_without_a_declared_variable_is_rejected()
    {
        string workspace = Workspace();

        ErrorOr<WorkingPathResolution> resolved = WorkingPathResolver.Resolve(
            Binding(workspace, (PathVariables.RootName, workspace)),
            "{缺少}/src",
            [PathVariables.RootName]);

        Assert.True(resolved.IsError);
        Assert.Contains("含未映射的路径变量", resolved.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "工作路径越出工作区时拒绝")]
    public void Working_path_outside_the_workspace_is_rejected()
    {
        string workspace = Workspace();

        ErrorOr<WorkingPathResolution> resolved = WorkingPathResolver.Resolve(
            Binding(workspace, (PathVariables.RootName, workspace)),
            "../escape",
            [PathVariables.RootName]);

        Assert.True(resolved.IsError);
        Assert.Contains("不是工作区内的合法路径", resolved.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "工作路径可以是根变量所在的上级工作区目录")]
    public void Working_path_may_be_a_workspace_directory_above_the_root_variable()
    {
        string workspace = Workspace();

        ErrorOr<WorkingPathResolution> resolved = WorkingPathResolver.Resolve(
            Binding(workspace, (PathVariables.RootName, Path.Combine(workspace, "task"))),
            "..",
            [PathVariables.RootName]);

        Assert.False(resolved.IsError);
        Assert.Equal(workspace, resolved.Value.Path.Value);
    }

    [Fact(DisplayName = "根变量未连接时拒绝")]
    public void Missing_root_mapping_is_rejected()
    {
        string workspace = Workspace();
        ToolBinding binding = new(new Ports(new Dictionary<string, string>()), new Dictionary<string, ExecutionPortName>(), workspace);

        ErrorOr<WorkingPathResolution> resolved = WorkingPathResolver.Resolve(
            binding,
            null,
            [PathVariables.RootName]);

        Assert.True(resolved.IsError);
        Assert.Contains("路径变量 root 未连接或为空", resolved.FirstError.Description, StringComparison.Ordinal);
    }

    private static string Workspace() =>
        Path.Combine(Path.GetTempPath(), "kuroe-tests", Guid.NewGuid().ToString("N"));

    private static ToolBinding Binding(string workspace, params (string Name, string Value)[] values) =>
        new(
            new Ports(values.ToDictionary(value => value.Name, value => value.Value)),
            values.ToDictionary(value => value.Name, value => new ExecutionPortName(value.Name)),
            workspace);

    /// <summary>按变量名给出端口文本的访问。</summary>
    private sealed class Ports(IReadOnlyDictionary<string, string> texts) : IExecutionPortAccess
    {
        public IReadOnlyList<ExecutionOutputPort> Outputs => [];

        public string? Text(ExecutionPortName port) =>
            texts.TryGetValue(port.Value, out string? text) ? text : null;
    }
}