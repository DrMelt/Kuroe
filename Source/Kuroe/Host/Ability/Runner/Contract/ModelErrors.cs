using ErrorOr;

namespace Kuroe.Host.Ability.Runner.Contract;

/// <summary>模型侧的错误构造。</summary>
public static class ModelErrors
{
    /// <summary>未选择模型。</summary>
    public static Error ModelNotSelected() => Error.Validation(ModelErrorCodes.NotSelected, "当前未选择模型。");
}
