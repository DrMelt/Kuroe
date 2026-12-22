namespace Kuroe.Presentation.Contract;

/// <summary>界面线程投递端口：后台侧只交出动作，何时执行由界面决定。逻辑层不接触界面库的调度类型。</summary>
public interface IUiDispatcher
{
    /// <summary>把动作交给界面线程执行。已在界面线程时立即执行。</summary>
    void Post(Action action);
}
