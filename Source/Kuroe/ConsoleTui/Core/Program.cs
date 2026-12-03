using Kuroe.ConsoleTui;
using Terminal.Gui.App;

// 全屏界面要读键盘，输入或输出被重定向时拒绝启动
if (!InteractiveTerminal.IsAvailable(System.Console.IsInputRedirected, System.Console.IsOutputRedirected))
{
    await System.Console.Error.WriteLineAsync("需要可交互的终端，输入或输出被重定向。");

    return 1;
}

// 装配与交互逐步并入，当前只建立全屏界面的生命周期
using IApplication application = Application.Create().Init();

return 0;