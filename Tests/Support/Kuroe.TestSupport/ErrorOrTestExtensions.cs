using ErrorOr;

namespace Kuroe.TestSupport;

/// <summary>测试里的 ErrorOr 取值辅助：出错时把全部错误码与说明拼进异常信息。</summary>
public static class ErrorOrTestExtensions
{
    /// <summary>出错时抛出异常，异常信息含全部错误码与说明。</summary>
    public static T ThrowIfError<T>(this ErrorOr<T> result) =>
        result.IsError
            ? throw new InvalidOperationException(Describe(result.ErrorsOrEmptyList))
            : result.Value;

    /// <summary>出错时抛出异常，异常信息含全部错误码与说明。</summary>
    public static void ThrowIfError(this ErrorOr<Success> result)
    {
        if (result.IsError)
        {
            throw new InvalidOperationException(Describe(result.ErrorsOrEmptyList));
        }
    }

    private static string Describe(IReadOnlyList<Error> errors) =>
        string.Join("；", errors.Select(error => $"{error.Code} {error.Description}"));
}
