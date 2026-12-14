using Kuroe.Console.Input;

namespace Kuroe.Console.PortContract;

/// <summary>页面表单：稳定标识、标题、项、提交命令与提交提示。稳定标识相同即沿用同一份输入，
/// 提交失败与刷新不丢失已填内容，切换流程或重新进入时标识变化即重建。</summary>
/// <param name="Key">稳定标识。</param>
/// <param name="Title">表单标题。</param>
/// <param name="Items">可编辑字段与只读项，按声明顺序。</param>
/// <param name="Submit">提交表单的页面命令。</param>
/// <param name="Hint">提交提示。</param>
internal sealed record PageForm(
    string Key,
    string Title,
    IReadOnlyList<FormItem> Items,
    PageCommand Submit,
    string Hint);