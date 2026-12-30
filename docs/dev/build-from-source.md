# 从源码构建

## 环境要求

构建机需要 .NET SDK 10.0CI 使用同一份 `global.json` 选择 SD。

## 依赖准备

ApiHub 未发布到 nuget.org，`nuget.config` 的 local 源指向仓库内的 `packages/`，该目录不入库。克隆后在仓库根目录下载 release 的四个包：

```powershell
$ver = '0.4.0-alpha'
'ApiHub', 'ApiHub.ChatClient', 'ApiHub.Json', 'ApiHub.Contract' | ForEach-Object {
    Invoke-WebRequest "https://github.com/DrMelt/ApiHub/releases/download/v$ver/$_.$ver.nupkg" -OutFile "packages/$_.$ver.nupkg"
}
```

## 构建与测试

在仓库根目录执行：

```powershell
dotnet build Kuroe.slnx
dotnet test --solution Kuroe.slnx
```

提交前按 CI 的 Release 配置验证，并检查格式与传递依赖是否存在已知漏洞：

```powershell
dotnet format Kuroe.slnx --severity info --verify-no-changes
dotnet build Kuroe.slnx -c Release
dotnet test --solution Kuroe.slnx --configuration Release --no-build
dotnet list Kuroe.slnx package --vulnerable --include-transitive
```

## 源码运行

### Kuroe.Console

```powershell
dotnet run --project Source/Kuroe/Entry/Console -- -d <工作目录>
```

### Kuroe.Cli

```powershell
dotnet run --project Source/Kuroe/Entry/Cli -- <命令> -d <工作目录>
```

### Kuroe.Server

```powershell
dotnet run --project Source/Kuroe/Entry/Server -- -d <工作目录> [--url <监听地址>]
```

默认监听 `http://127.0.0.1:9680`，可用 `--url` 或环境变量 `KUROE_SERVER_URL` 覆盖；接口提供任务、执行、等待交付、流程、会话、目录、设置、工具与事件流，见 [HTTP 接口](../user/server/http-api.md)。

### Kuroe.EventGateway

```powershell
dotnet run --project Source/Kuroe/Entry/EventGateway -- -d <工作目录> [--url <监听地址>] [--server <服务端地址>]
```

默认监听 `http://127.0.0.1:9681`，默认在进程内装配本地工作目录会话；给出 `--server` 时连接 Kuroe.Server。配置与用法见[事件入口](../user/server/event-gateway.md)。

## 发布

发布时不指定运行时标识，得到与操作系统和处理器架构无关的产物：

### Console 发布

```powershell
dotnet publish Source/Kuroe/Entry/Console -c Release -p:UseAppHost=false -o <输出目录>
```

### CLI 发布

```powershell
dotnet publish Source/Kuroe/Entry/Cli -c Release -p:UseAppHost=false -o <输出目录>
```

### Server 发布

```powershell
dotnet publish Source/Kuroe/Entry/Server -c Release -p:UseAppHost=false -o <输出目录>
```

### 事件入口发布

```powershell
dotnet publish Source/Kuroe/Entry/EventGateway -c Release -p:UseAppHost=false -o <输出目录>
```

Console、CLI、Server 与事件入口可以发布到各自目录，Console、Server 与事件入口的产物包含 `source/`，CLI 的产物不含 `source/`，见[导出资料](../user/reference/tools/source.md)。发布前会删除输出目录下的 `source/`，按本次构建重新生成；同一目录重复发布不会保留上次导出的文件。产物形态、目标机要求与工作目录见[安装与运行](../user/usage/install-and-run.md)。

单文件、自包含与 AOT 发布都要求指定运行时标识，产物按平台生成，不能作为跨平台产物分发。