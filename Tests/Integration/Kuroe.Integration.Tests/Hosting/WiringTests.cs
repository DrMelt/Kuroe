using ErrorOr;
using Kuroe.FlowDescription.Compilation.Contract;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Host.FlowIntegration.Library;
using Kuroe.Host.Ability.Runner.Llm.SessionState;
using Kuroe.Host.Ability.Runner.Llm.Tool;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Connection;
using Kuroe.Host.Ability.Tool.Surface.Contract.Catalog;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Assistant;
using Kuroe.Host.Composition;
using Kuroe.Host.Composition.CatalogModel;
using Kuroe.Host.Composition.Configuration;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Host.FlowIntegration.GraphFlow;
using Kuroe.Host.Platform;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.TaskModel.Runtime;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Kuroe.Integration.Tests.Hosting;

/// <summary>不接模型地解析整张服务图：推进、执行与会话装配都建得起来。
/// 其余测试用替身运行器接管 Llm 节点，内建节点使用各自运行器。</summary>
public sealed class WiringTests
{
    private static readonly string Root = FixedTestRoot.Of("integration-wiring");

    [Fact(DisplayName = "真实执行运行器可解析")]
    public void RealExecutionRunnerResolves()
    {
        using ServiceProvider provider = Services();

        Assert.NotEmpty(provider.GetServices<IExecutionRunnerFactory>());
        Assert.NotNull(provider.GetRequiredService<Kernel.Execution.ExecutionRuntime>());
        Assert.NotNull(provider.GetRequiredService<SessionFactory>());
    }

    [Fact(DisplayName = "MCP 配置在启动期校验，不连接服务端")]
    public void McpConfigurationLoadsWithoutConnecting()
    {
        InMemoryWorkspaceFiles files = Workspace();
        files.AddFile(Path.Combine(Root, ".kuroe", "config", "mcp.json"), """
            {
              "Servers": [
                { "Name": "files", "Transport": "stdio", "Command": "missing-program", "Arguments": ["--x"] },
                { "Name": "remote", "Transport": "http", "Endpoint": "https://example.invalid/mcp" }
              ]
            }
            """);

        using ServiceProvider provider = Services(files);

        Assert.Equal(2, provider.GetRequiredService<IReadOnlyList<McpServerDefinition>>().Count);
        Assert.NotNull(provider.GetRequiredService<IMcpServerConnector>());
        Assert.NotNull(provider.GetRequiredService<ToolSet>());
    }

    [Fact(DisplayName = "MCP 配置格式错误时启动失败")]
    public void InvalidMcpConfigurationFailsStartup()
    {
        InMemoryWorkspaceFiles files = Workspace();
        files.AddFile(Path.Combine(Root, ".kuroe", "config", "mcp.json"), """
            { "Servers": [ { "Name": "files", "Transport": "pipe" } ] }
            """);

        ErrorOr<KuroeComposition> startup = Compose(new ServiceCollection(), files);

        startup.AssertErrorCode(ErrorCodes.ToolInvalid);
    }

    [Fact(DisplayName = "MCP stdio 服务契约接入流程编译，默认 root 可省略映射")]
    public void McpStdioContractsReachFlowCompilation()
    {
        InMemoryWorkspaceFiles files = Workspace();
        files.AddFile(Path.Combine(Root, ".kuroe", "config", "mcp.json"), """
            {
              "Servers": [
                { "Name": "files", "Transport": "stdio", "Command": "npx", "WorkingDirectory": "{project}/src" }
              ]
            }
            """);
        files.AddFile(Path.Combine(Root, ".kuroe", "config", "flows.flow.json"), """
            {
              "Flows": [
                {
                  "Name": "默认",
                  "Ports": [
                    { "Name": "目标", "Type": "Text" },
                    { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }
                  ],
                  "Root": {
                    "Name": "整体",
                    "Kind": "Container",
                    "Inputs": [
                      { "Name": "目标", "Type": "Text" },
                      { "Name": "MODEL_NAME", "Type": "Text" }
                    ],
                    "From": [ { "目标": "@目标" } ],
                    "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                    "Nodes": [
                      {
                        "Name": "实施",
                        "Kind": "Llm",
                        "Inputs": [
                          { "Name": "目标", "Type": "Text" },
                          { "Name": "MODEL_NAME", "Type": "Text" },
                          { "Name": "项目", "Type": "Text" }
                        ],
                        "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                        "From": [ { "目标": "@目标" }, { "项目": "@目标" } ],
                        "Parameters": {
                          "Model": "MODEL_NAME",
                          "PromptInputs": ["目标"],
                          "Tools": ["mcp/files"],
                          "ToolPorts": { "mcp/files": { "project": "项目" } }
                        }
                      }
                    ]
                  }
                }
              ]
            }
            """);
        var services = new ServiceCollection();
        services.AddLogging();
        ErrorOr<KuroeComposition> composition = Compose(services, files);

        Assert.False(composition.IsError, composition.ErrorsText());
        ToolContract contract = Assert.Single(composition.Value.McpContracts);
        Assert.Equal("mcp/files", contract.Path);
        Assert.True(contract.Subtree);
        Assert.Equal([PathVariables.RootName, "project"], contract.Variables);
        Assert.Equal([PathVariables.RootName], contract.OptionalVariables);

        ErrorOr<Success> graph = services.AddKuroeGraphFlows(composition.Value);
        Assert.False(graph.IsError, graph.ErrorsText());
    }

    [Fact(DisplayName = "MCP 白名单缺少模板变量映射时流程导入失败")]
    public void McpMappingMissingRequiredTemplateVariableFailsFlowCompilation()
    {
        InMemoryWorkspaceFiles files = Workspace();
        files.AddFile(Path.Combine(Root, ".kuroe", "config", "mcp.json"), """
            {
              "Servers": [
                { "Name": "files", "Transport": "stdio", "Command": "npx", "WorkingDirectory": "{project}/src" }
              ]
            }
            """);
        files.AddFile(Path.Combine(Root, ".kuroe", "config", "flows.flow.json"), """
            {
              "Flows": [
                {
                  "Name": "默认",
                  "Ports": [
                    { "Name": "目标", "Type": "Text" },
                    { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }
                  ],
                  "Root": {
                    "Name": "实施",
                    "Kind": "Llm",
                    "Inputs": [
                      { "Name": "目标", "Type": "Text" },
                      { "Name": "MODEL_NAME", "Type": "Text" }
                    ],
                    "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                    "From": [ { "目标": "@目标" } ],
                    "Parameters": {
                      "Model": "MODEL_NAME",
                      "PromptInputs": ["目标"],
                      "Tools": ["mcp/files"]
                    }
                  }
                }
              ]
            }
            """);
        var services = new ServiceCollection();
        services.AddLogging();
        ErrorOr<KuroeComposition> composition = Compose(services, files);
        Assert.False(composition.IsError, composition.ErrorsText());

        ErrorOr<Success> graph = services.AddKuroeGraphFlows(composition.Value);

        Assert.False(graph.IsError, graph.ErrorsText());
        using ServiceProvider provider = services.BuildServiceProvider();
        FlowFailure failure = Assert.Single(
            provider.GetRequiredService<IFlowImplementationFailures>().Failures);
        Assert.Contains(failure.Errors, error => error.Description.Contains("缺少路径变量 project", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "配置的命令工具加入工具面")]
    public void ConfiguredCommandToolsJoinTheToolFace()
    {
        InMemoryWorkspaceFiles files = Workspace();
        files.AddFile(Path.Combine(Root, ".kuroe", "config", "tools.json"), """
            {
              "Tools": [
                { "Name": "RunDiff", "Template": ["git", "diff", "{path}"], "Parameters": [ { "Name": "path", "Required": true } ] }
              ]
            }
            """);

        using ServiceProvider provider = Services(files);

        ToolSet tools = provider.GetRequiredService<ToolSet>();
        Assert.Contains(new ToolName("RunDiff"), tools.Names);
        Assert.Contains(new ToolName("GetLocalTime"), tools.Names);
    }

    [Fact(DisplayName = "命令工具重复内置路径时启动失败")]
    public void CommandToolDuplicatingBuiltinPathFailsStartup()
    {
        InMemoryWorkspaceFiles files = Workspace();
        files.AddFile(Path.Combine(Root, ".kuroe", "config", "tools.json"), """
            {
              "Tools": [
                { "Name": "GetLocalTime", "Template": ["cmd", "/c", "echo", "x"] }
              ]
            }
            """);

        ErrorOr<KuroeComposition> startup = Compose(new ServiceCollection(), files);

        startup.AssertErrorCode(ErrorCodes.ToolDuplicate);
    }

    [Fact(DisplayName = "命令工具与内置调用名冲突时启动失败")]
    public void CommandToolCollidingWithABuiltinCallNameFailsStartup()
    {
        InMemoryWorkspaceFiles files = Workspace();
        files.AddFile(Path.Combine(Root, ".kuroe", "config", "tools.json"), """
            {
              "Tools": [
                { "Name": "ReadFile", "Group": "file_read", "Template": ["cmd", "/c", "echo", "x"] }
              ]
            }
            """);

        ErrorOr<KuroeComposition> startup = Compose(new ServiceCollection(), files);

        Assert.Equal(ErrorCodes.ToolCallName, startup.FirstError.Code);
    }

    [Fact(DisplayName = "每个注册工具都有模型接口接受的名称")]
    public void EveryRegisteredToolHasANameTheModelInterfaceAccepts()
    {
        using ServiceProvider provider = Services();

        IReadOnlyList<string> names = [.. provider.GetRequiredService<ToolSet>()
            .Definitions
            .Select(definition => definition.Path.CallName.Value)];

        Assert.Contains("file_read_ReadFile", names);
        Assert.All(names, name => Assert.Matches("^[a-zA-Z0-9_-]+$", name));
    }

    [Fact(DisplayName = "内置 Git 工具加入工具面")]
    public void BuiltinGitToolsJoinTheToolFace()
    {
        using ServiceProvider provider = Services();

        IReadOnlyList<string> paths =
            [.. provider.GetRequiredService<ToolSet>()
                .Definitions.Select(definition => definition.Path.Value)];
        Assert.Contains("git/read/Status", paths);
        Assert.Contains("git/write/Restore", paths);
        Assert.Contains("git/branch/Switch", paths);
    }

    [Fact(DisplayName = "内置 dotnet 工具加入工具面")]
    public void BuiltinDotnetToolsJoinTheToolFace()
    {
        using ServiceProvider provider = Services();

        IReadOnlyList<string> paths =
            [.. provider.GetRequiredService<ToolSet>()
                .Definitions.Select(definition => definition.Path.Value)];

        Assert.Contains("dotnet/read/Info", paths);
        Assert.Contains("dotnet/write/Build", paths);
    }

    [Fact(DisplayName = "宿主需要的每个服务都可解析")]
    public void EveryServiceTheHostNeedsResolves()
    {
        using ServiceProvider provider = Services();

        Assert.NotNull(provider.GetRequiredService<SettingsProvider>());
        Assert.NotNull(provider.GetRequiredService<CatalogService>());
        Assert.NotNull(provider.GetRequiredService<FlowLibrary>());
        Assert.NotNull(provider.GetRequiredService<ModelService>());
        Assert.NotNull(provider.GetRequiredService<ToolSet>());
        Assert.NotNull(provider.GetRequiredService<TaskRegistry>());
        Assert.NotNull(provider.GetRequiredService<Kernel.Execution.ExecutionDispatcher>());
        Assert.NotNull(provider.GetRequiredService<IExecutionRuntime>());
        Assert.NotNull(provider.GetRequiredService<TaskService>());
        Assert.NotNull(provider.GetRequiredService<ITaskControl>());
        Assert.NotEmpty(provider.GetServices<IToolSource>());
    }

    [Fact(DisplayName = "图流程装配按选项登记自定义端口类型")]
    public void CustomPortTypesRegisteredInGraphFlowOptionsReachTheRegistry()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        ErrorOr<KuroeComposition> composition = Compose(services, Workspace());
        Assert.False(composition.IsError, composition.ErrorsText());

        ErrorOr<Success> graph = services.AddKuroeGraphFlows(
            composition.Value,
            new GraphFlowOptions
            {
                RegisterPortTypes = ports => ports.Register(
                    "Audit",
                    PortSemantics.Text,
                    PortMode.Plain,
                    PortMode.Plain),
            });
        Assert.False(graph.IsError, graph.ErrorsText());

        using ServiceProvider provider = services.BuildServiceProvider();
        IPortTypeRegistry registry = provider.GetRequiredService<IPortTypeRegistry>();
        Assert.True(registry.TryParse("audit", out PortType type));
        Assert.Equal("Audit", type.Name);
    }

    private static InMemoryWorkspaceFiles Workspace() => new();

    private static ErrorOr<KuroeComposition> Compose(
        IServiceCollection services,
        InMemoryWorkspaceFiles files) =>
        services.AddKuroeComposition(
            KuroePaths.At(Root),
            TestEnvironment.Options(files, new InMemoryTaskLeaseStores()));

    private static ServiceProvider Services() => Services(Workspace());

    private static ServiceProvider Services(InMemoryWorkspaceFiles files)
    {
        var services = new ServiceCollection();
        services.AddLogging();

        ErrorOr<KuroeComposition> composition = Compose(services, files);
        Assert.False(composition.IsError, composition.ErrorsText());

        ErrorOr<Success> graph = services.AddKuroeGraphFlows(composition.Value);
        Assert.False(graph.IsError, graph.ErrorsText());

        ErrorOr<Success> assistant = services.AddKuroeAssistant(composition.Value, Path.Combine(Root, "source"));
        Assert.False(assistant.IsError, assistant.ErrorsText());

        return services.BuildServiceProvider();
    }
}
