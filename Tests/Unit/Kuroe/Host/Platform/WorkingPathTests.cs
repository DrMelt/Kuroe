using ErrorOr;
using Xunit;

namespace Kuroe.Host.Platform.Tests;

/// <summary>工作路径的解析：模板展开、路径变量取值与工作区边界。</summary>
public sealed class WorkingPathTests
{
    [Fact(DisplayName = "模板缺省时取根变量的值")]
    public void EmptyTemplateTakesTheRootVariable()
    {
        string workspace = Workspace();
        string task = Path.Combine(workspace, "task");

        ErrorOr<WorkingPathResolution> resolved = WorkingPath.Resolve(
            workspace,
            Variable((PathVariables.RootName, task)),
            null,
            [PathVariables.RootName]);

        Assert.False(resolved.IsError);
        Assert.Equal(task, resolved.Value.Path.Value);
        Assert.Equal(task, resolved.Value.Variables[PathVariables.RootName].Value);
    }

    [Fact(DisplayName = "空白模板按缺省处理")]
    public void BlankTemplateTakesTheRootVariable()
    {
        string workspace = Workspace();

        ErrorOr<WorkingPathResolution> resolved = WorkingPath.Resolve(
            workspace,
            Variable((PathVariables.RootName, workspace)),
            "   ",
            [PathVariables.RootName]);

        Assert.False(resolved.IsError);
        Assert.Equal(workspace, resolved.Value.Path.Value);
    }

    [Fact(DisplayName = "模板的相对路径按根变量解析")]
    public void RelativeTemplateResolvesAgainstTheRootVariable()
    {
        string workspace = Workspace();
        string task = Path.Combine(workspace, "task");

        ErrorOr<WorkingPathResolution> resolved = WorkingPath.Resolve(
            workspace,
            Variable((PathVariables.RootName, task)),
            "src",
            [PathVariables.RootName]);

        Assert.False(resolved.IsError);
        Assert.Equal(Path.Combine(task, "src"), resolved.Value.Path.Value);
    }

    [Fact(DisplayName = "模板按根变量名展开绝对路径")]
    public void TemplateExpandsTheRootPlaceholder()
    {
        string workspace = Workspace();
        string task = Path.Combine(workspace, "task");

        ErrorOr<WorkingPathResolution> resolved = WorkingPath.Resolve(
            workspace,
            Variable((PathVariables.RootName, task)),
            "{root}/src",
            [PathVariables.RootName]);

        Assert.False(resolved.IsError);
        Assert.Equal(Path.Combine(task, "src"), resolved.Value.Path.Value);
    }

    [Fact(DisplayName = "模板可以引用其他路径变量")]
    public void TemplateCanReferenceAnotherPathVariable()
    {
        string workspace = Workspace();
        string project = Path.Combine(workspace, "project");

        ErrorOr<WorkingPathResolution> resolved = WorkingPath.Resolve(
            workspace,
            Variable((PathVariables.RootName, workspace), ("目标", project)),
            "{目标}/src",
            [PathVariables.RootName, "目标"]);

        Assert.False(resolved.IsError);
        Assert.Equal(Path.Combine(project, "src"), resolved.Value.Path.Value);
    }

    [Fact(DisplayName = "模板含未映射变量时拒绝")]
    public void TemplateWithoutADeclaredVariableIsRejected()
    {
        string workspace = Workspace();

        ErrorOr<WorkingPathResolution> resolved = WorkingPath.Resolve(
            workspace,
            Variable((PathVariables.RootName, workspace)),
            "{缺少}/src",
            [PathVariables.RootName]);

        Assert.True(resolved.IsError);
        Assert.Equal("Path", resolved.FirstError.Code);
        Assert.Equal("工作路径 {缺少}/src 含未映射的路径变量。", resolved.FirstError.Description);
    }

    [Fact(DisplayName = "工作路径越出工作区时拒绝")]
    public void WorkingPathOutsideTheWorkspaceIsRejected()
    {
        string workspace = Workspace();

        ErrorOr<WorkingPathResolution> resolved = WorkingPath.Resolve(
            workspace,
            Variable((PathVariables.RootName, workspace)),
            "../escape",
            [PathVariables.RootName]);

        Assert.True(resolved.IsError);
        Assert.Equal("Path", resolved.FirstError.Code);
        Assert.Equal("工作路径 ../escape 不是工作区内的合法路径。", resolved.FirstError.Description);
    }

    [Fact(DisplayName = "工作路径可以是根变量所在的上级工作区目录")]
    public void WorkingPathMayBeAWorkspaceDirectoryAboveTheRootVariable()
    {
        string workspace = Workspace();

        ErrorOr<WorkingPathResolution> resolved = WorkingPath.Resolve(
            workspace,
            Variable((PathVariables.RootName, Path.Combine(workspace, "task"))),
            "..",
            [PathVariables.RootName]);

        Assert.False(resolved.IsError);
        Assert.Equal(workspace, resolved.Value.Path.Value);
    }

    [Fact(DisplayName = "根变量未连接时拒绝")]
    public void MissingRootMappingIsRejected()
    {
        string workspace = Workspace();

        ErrorOr<WorkingPathResolution> resolved = WorkingPath.Resolve(
            workspace,
            Variable(),
            null,
            [PathVariables.RootName]);

        Assert.True(resolved.IsError);
        Assert.Equal("Path", resolved.FirstError.Code);
        Assert.Equal("路径变量 root 未连接或为空。", resolved.FirstError.Description);
    }

    private static string Workspace() =>
        Path.Combine(Path.GetTempPath(), "kuroe-tests", "working-path-tests");

    private static Func<string, string?> Variable(params (string Name, string Value)[] values)
    {
        Dictionary<string, string> texts = values.ToDictionary(value => value.Name, value => value.Value);

        return name => texts.TryGetValue(name, out string? text) ? text : null;
    }
}