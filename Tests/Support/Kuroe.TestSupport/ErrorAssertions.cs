using ErrorOr;
using Xunit;

namespace Kuroe.TestSupport;

/// <summary>错误断言：错误码是判定依据，错误说明只用于展示断言。</summary>
public static class ErrorAssertions
{
    /// <summary>断言结果出错：错误码为给定码，说明文本为给定文本。</summary>
    public static void AssertError<T>(this ErrorOr<T> result, string code, string description)
    {
        Assert.True(result.IsError, $"应当出错并给出错误码 {code}。");
        Assert.Equal(code, result.FirstError.Code);
        Assert.Equal(description, result.FirstError.Description);
    }

    /// <summary>断言结果出错：错误码为给定码，说明文本为给定文本。</summary>
    public static void AssertError(this ErrorOr<Success> result, string code, string description)
    {
        Assert.True(result.IsError, $"应当出错并给出错误码 {code}。");
        Assert.Equal(code, result.FirstError.Code);
        Assert.Equal(description, result.FirstError.Description);
    }

    /// <summary>断言结果出错，错误码为给定码。</summary>
    public static void AssertErrorCode<T>(this ErrorOr<T> result, string code)
    {
        Assert.True(result.IsError, $"应当出错并给出错误码 {code}。");
        Assert.Equal(code, result.FirstError.Code);
    }

    /// <summary>断言结果出错，错误码为给定码。</summary>
    public static void AssertErrorCode(this ErrorOr<Success> result, string code)
    {
        Assert.True(result.IsError, $"应当出错并给出错误码 {code}。");
        Assert.Equal(code, result.FirstError.Code);
    }

    /// <summary>断言错误集合的错误码与说明逐条对应给定预期。</summary>
    public static void AssertErrors(
        IReadOnlyList<(string Code, string Description)> errors,
        params (string Code, string Description)[] expected)
    {
        Assert.Equal([.. expected.Select(error => error.Code)], errors.Select(error => error.Code));
        Assert.Equal([.. expected.Select(error => error.Description)], errors.Select(error => error.Description));
    }

    /// <summary>断言错误集合里有一条错误：错误码与说明都对应给定预期。</summary>
    public static void AssertErrorsContain(
        IReadOnlyList<(string Code, string Description)> errors,
        (string Code, string Description) expected)
    {
        Assert.Contains(errors, error => error.Code == expected.Code && error.Description == expected.Description);
    }

    /// <summary>断言错误集合里有一条错误：错误码为给定码，说明文本包含给定片段。</summary>
    public static void AssertErrorsContainText(
        IReadOnlyList<(string Code, string Description)> errors,
        string code,
        string text)
    {
        Assert.Contains(errors, error => error.Code == code);
        Assert.Contains(
            errors,
            error => error.Description.Contains(text, StringComparison.Ordinal));
    }

    /// <summary>断言错误集合里有一条错误：错误码与说明都对应给定预期。</summary>
    public static void AssertErrorsContain(
        IReadOnlyList<Error> errors,
        (string Code, string Description) expected) =>
        AssertErrorsContain(
            [.. errors.Select(error => (error.Code, error.Description))],
            expected);

    /// <summary>断言错误集合里有一条给定的错误码。</summary>
    public static void AssertErrorsContainCode(
        IReadOnlyList<(string Code, string Description)> errors,
        string code) =>
        Assert.Contains(errors, error => error.Code == code);

    /// <summary>断言错误集合里存在给定错误码。</summary>
    public static void AssertErrorsContainCode(IReadOnlyList<Error> errors, string code) =>
        Assert.Contains(errors, error => error.Code == code);

    /// <summary>断言结果出错且错误集合里存在给定错误码。</summary>
    public static void AssertErrorsContainCode<T>(this ErrorOr<T> result, string code)
    {
        Assert.True(result.IsError, $"应当出错并给出错误码 {code}。");
        Assert.Contains(result.ErrorsOrEmptyList, error => error.Code == code);
    }

    /// <summary>断言结果出错且错误集合里存在给定错误码。</summary>
    public static void AssertErrorsContainCode(this ErrorOr<Success> result, string code)
    {
        Assert.True(result.IsError, $"应当出错并给出错误码 {code}。");
        Assert.Contains(result.ErrorsOrEmptyList, error => error.Code == code);
    }

    /// <summary>断言错误集合的错误码与说明逐条对应给定预期。</summary>
    public static void AssertErrors(
        IReadOnlyList<Error> errors,
        params (string Code, string Description)[] expected) =>
        AssertErrors([.. errors.Select(error => (error.Code, error.Description))], expected);
}
