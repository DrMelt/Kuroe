namespace Kuroe.Console.PortContract;

/// <summary>启动摘要：当前模型、提供商与模型的数量、流程模板条数与工具数，供首屏横幅使用。
/// 由宿主装配处合成，展示层只读结果。</summary>
/// <param name="Model">当前选中模型的展示名，未选择时为空串。</param>
/// <param name="Providers">目录里的提供商数。</param>
/// <param name="Models">目录里的模型数。</param>
/// <param name="Flows">流程模板条数，按流程名去重。</param>
/// <param name="Tools">可用工具数。</param>
internal sealed record StartupSummary(string Model, int Providers, int Models, int Flows, int Tools);