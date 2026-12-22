using ErrorOr;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Xunit;

namespace Kuroe.Kernel.Execution.Contract.Tests;

/// <summary>执行失败原因：错误码与说明非空，元数据保留文本与标量，复制后不随调用方变化。</summary>
public sealed class ExecutionFailureTests
{
    [Fact(DisplayName = "由错误值建立失败原因并保留元数据文本")]
    public void FromErrorKeepsTextAndScalarMetadata()
    {
        Error error = Error.Failure(
            "Test.Failure",
            "失败。",
            new Dictionary<string, object>
            {
                ["文本"] = "值",
                ["数字"] = 42,
                ["布尔"] = true,
            });

        ExecutionFailure failure = ExecutionFailures.From(error);

        Assert.Equal("Test.Failure", failure.Code);
        Assert.Equal("失败。", failure.Message);
        Assert.NotNull(failure.Metadata);
        Assert.Equal("值", failure.Metadata["文本"]);
        Assert.Equal("42", failure.Metadata["数字"]);
        Assert.Equal("true", failure.Metadata["布尔"]);
    }

    [Fact(DisplayName = "元数据不保留结构化值")]
    public void FromErrorDropsStructuredMetadata()
    {
        Error error = Error.Failure(
            "Test.Failure",
            "失败。",
            new Dictionary<string, object> { ["对象"] = new object(), ["文本"] = "值" });

        ExecutionFailure failure = ExecutionFailures.From(error);

        Assert.Equal("Test.Failure", failure.Code);
        Assert.Equal("失败。", failure.Message);
        Assert.NotNull(failure.Metadata);
        Assert.False(failure.Metadata.ContainsKey("对象"));
        Assert.Equal("值", failure.Metadata["文本"]);
    }

    [Fact(DisplayName = "元数据只有结构化值时归一为不存在")]
    public void FromErrorWithOnlyStructuredMetadataKeepsNoMetadata()
    {
        Error error = Error.Failure(
            "Test.Failure",
            "失败。",
            new Dictionary<string, object> { ["对象"] = new object() });

        Assert.Null(ExecutionFailures.From(error).Metadata);
    }

    [Theory(DisplayName = "构造拒绝空白错误码与说明")]
    [InlineData("", "失败。")]
    [InlineData("Test.Failure", " ")]
    public void ConstructorRejectsBlankFields(string code, string message) =>
        Assert.Throws<ArgumentException>(() => new ExecutionFailure(code, message));

    [Fact(DisplayName = "空元数据归一为不存在")]
    public void EmptyMetadataBecomesNull() =>
        Assert.Null(new ExecutionFailure("Test.Failure", "失败。", new Dictionary<string, string>()).Metadata);

    [Fact(DisplayName = "构造时复制元数据字典")]
    public void ConstructorCopiesMetadata()
    {
        Dictionary<string, string> metadata = new() { ["键"] = "值" };
        ExecutionFailure failure = new("Test.Failure", "失败。", metadata);

        metadata["键"] = "改后";

        Assert.Equal("值", failure.Metadata!["键"]);
    }

    [Fact(DisplayName = "元数据空值归一为空串")]
    public void ConstructorNormalizesNullMetadataValue() =>
        Assert.Equal(
            string.Empty,
            new ExecutionFailure("Test.Failure", "失败。", new Dictionary<string, string> { ["键"] = null! })
                .Metadata!["键"]);

    [Fact(DisplayName = "空键不进入元数据")]
    public void ConstructorDropsBlankKeys() =>
        Assert.Null(new ExecutionFailure(
            "Test.Failure",
            "失败。",
            new Dictionary<string, string> { [" "] = "值" }).Metadata);
}