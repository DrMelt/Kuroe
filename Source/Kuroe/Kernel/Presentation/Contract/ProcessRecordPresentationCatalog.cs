using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Records;

namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>过程记录展示目录：按记录格式登记展示提供者。未登记格式由调用方回退文本；已登记格式的表现段由调用方与条目原文并列呈现，解码失败返回错误。</summary>
public sealed class ProcessRecordPresentationCatalog
{
    private readonly Dictionary<string, IProcessRecordPresenter> _byFormat = new(StringComparer.Ordinal);

    /// <summary>登记一个提供者。格式已登记时拒绝并返回错误。</summary>
    public ErrorOr<Success> Register(IProcessRecordPresenter presenter)
    {
        if (_byFormat.ContainsKey(presenter.Format))
        {
            return Error.Validation(
                PresentationErrorCodes.Provider,
                $"记录格式 {presenter.Format} 已登记展示提供者。");
        }

        _byFormat[presenter.Format] = presenter;

        return Result.Success;
    }

    /// <summary>给定格式是否有展示提供者。</summary>
    public bool Handles(string format) => _byFormat.ContainsKey(format);

    /// <summary>按记录格式取展示提供者并解码表现段。格式没有提供者或解码失败时返回错误。</summary>
    public ErrorOr<FlowPresentationSection> Section(ProcessRecordEntry entry)
    {
        if (!_byFormat.TryGetValue(entry.Format, out IProcessRecordPresenter? presenter))
        {
            return Error.Validation(
                PresentationErrorCodes.Provider,
                $"记录格式 {entry.Format} 没有展示提供者。");
        }

        try
        {
            return presenter.Present(entry);
        }
        catch (Exception exception)
        {
            return Error.Failure(
                PresentationErrorCodes.Report,
                $"记录格式 {entry.Format} 的表现段无法给出：{exception.Message}");
        }
    }
}
