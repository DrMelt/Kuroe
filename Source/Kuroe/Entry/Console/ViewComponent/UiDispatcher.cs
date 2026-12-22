using Terminal.Gui.App;
using Kuroe.Presentation.Contract;

namespace Kuroe.Console.ViewComponent;

/// <summary>界面线程投递的界面适配：把动作交给 Terminal.Gui 的界面循环，未初始化时直接执行。</summary>
/// <param name="application">界面应用实例。</param>
internal sealed class UiDispatcher(IApplication application) : IUiDispatcher
{
    /// <inheritdoc/>
    public void Post(Action action)
    {
        if (application.Initialized)
        {
            application.Invoke(action);

            return;
        }

        action();
    }
}
