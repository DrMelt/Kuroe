using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Surface.Contract.Tests;

/// <summary>工具函数：函数定义绑上类型化调用体或无参调用体后按实参执行。</summary>
public sealed class ToolFunctionTests
{
    [Fact(DisplayName = "绑定按输入模型接收实参")]
    public void BindInvokesWithTheTypedInputModel()
    {
        BindingSampleInput? captured = null;
        ToolFunction function = ToolFunction.Bind(Definition, BindingSampleJson.Default.BindingSampleInput, input =>
        {
            captured = input;

            return ToolPayload.Empty;
        });

        ErrorOr<ToolPayload> result = function.Invoke(new ToolCallArguments(new Dictionary<string, object?>
        {
            ["text"] = "值",
            ["flag"] = true,
            ["files"] = FileValues,
        }));

        Assert.False(result.IsError);
        BindingSampleInput input = Assert.IsType<BindingSampleInput>(captured);
        Assert.Equal("值", input.Text);
        Assert.True(input.Flag);
        Assert.Equal(["一", "二"], input.Files);
    }

    [Fact(DisplayName = "绑定拒绝缺失必填属性")]
    public void BindRejectsAMissingRequiredProperty()
    {
        ToolFunction function = ToolFunction.Bind(
            Definition,
            BindingSampleJson.Default.BindingSampleInput,
            _ => ToolPayload.Empty);

        ErrorOr<ToolPayload> result = function.Invoke(new ToolCallArguments(new Dictionary<string, object?>()));

        result.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("缺少参数 text", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "绑定无输入调用体")]
    public void BindWithNoInputInvokesTheBody()
    {
        bool invoked = false;
        ToolFunction function = ToolFunction.Bind(Definition, () =>
        {
            invoked = true;

            return ToolPayload.Empty;
        });

        ErrorOr<ToolPayload> result = function.Invoke(new ToolCallArguments(new Dictionary<string, object?>()));

        Assert.False(result.IsError);
        Assert.True(invoked);
    }

    [Fact(DisplayName = "异步绑定等待调用体并收到取消令牌")]
    public async Task BindAsyncAwaitsTheBodyWithTheCancellationToken()
    {
        using CancellationTokenSource source = new();
        CancellationToken received = default;
        ToolFunction function = ToolFunction.BindAsync(Definition, async (arguments, cancellationToken) =>
        {
            received = cancellationToken;
            await Task.Yield();

            return ToolPayload.Empty;
        });

        ErrorOr<ToolPayload> result = await function.InvokeAsync(
            new ToolCallArguments(new Dictionary<string, object?>()),
            source.Token);

        Assert.False(result.IsError);
        Assert.Equal(source.Token, received);
    }

    [Fact(DisplayName = "同步调用等待异步调用体完成")]
    public void InvokeWaitsForAnAsynchronousBody()
    {
        ToolFunction function = ToolFunction.BindAsync(Definition, async (_, _) =>
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);

            return ToolErrors.Execute("失败");
        });

        ErrorOr<ToolPayload> result = function.Invoke(new ToolCallArguments(new Dictionary<string, object?>()));

        result.AssertErrorCode(ToolErrorCodes.Execute);
    }

    private static readonly ToolDefinition Definition = new(
        new ToolPath("Test"),
        "测试",
        ToolInputSchema.FromType(BindingSampleJson.Default.BindingSampleInput))
    {
        ReturnSchema = ToolReturnSchema.Empty,
    };

    private static readonly string[] FileValues = ["一", "二"];
}