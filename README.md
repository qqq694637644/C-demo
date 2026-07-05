# C-demo 在线授权客户端 SDK

这是一个面向 .NET 桌面软件的在线授权客户端示例，配合小型授权服务器使用。

当前仓库包含：

```text
src/AuthClientSdk/          独立授权客户端 SDK
src/Cdemo.Desktop/          WinForms 示例程序
tests/AuthClientSdk.Tests/  无外部测试框架的 SDK 行为测试
docs/REACTOR_INTEGRATION.md .NET Reactor 集成建议
```

## 功能

- 首次输入卡密调用 `/api/v1/activate` 激活。
- 自动生成本机 Hardware ID，用于服务器侧一机一授权绑定。
- 启动时调用 `/api/v1/verify`，启动必须在线验证成功。
- 运行中调用 `/api/v1/heartbeat`，默认每 10 分钟一次。
- 心跳返回过期、禁用、硬件不匹配等服务端拒绝时立即退出。
- 网络异常不会立刻退出，但距离最后一次成功服务器验证超过 10 小时后退出。
- 本地只保存卡密、授权 ID 和最后成功验证时间；本地数据不作为授权是否有效的判断依据。

## 授权服务器配置

复制示例配置：

```text
src/Cdemo.Desktop/authsettings.example.json -> authsettings.json
```

修改：

```json
{
  "authorization": {
    "serverBaseUrl": "https://your-auth-server.example.com",
    "clientVersion": "1.0.0",
    "heartbeatIntervalMinutes": 10,
    "maxHeartbeatOutageHours": 10,
    "requestTimeoutSeconds": 10
  }
}
```

生产环境必须使用 HTTPS 授权服务器。SDK 只允许 `http://localhost` / `http://127.0.0.1` 作为本地开发例外。

## 客户端流程

### 首次激活

1. 软件启动。
2. 本地没有授权信息。
3. 弹出激活窗口。
4. 客户输入卡密。
5. 客户端提交：

```json
{
  "license_key": "XXXX-XXXX-XXXX-XXXX",
  "hardware_id": "当前机器码哈希",
  "client_version": "1.0.0"
}
```

6. 服务器返回成功后，本地保存卡密和授权 ID。

### 后续启动

1. 软件读取本地卡密或授权 ID。
2. 重新计算当前机器 Hardware ID。
3. 调用 `/api/v1/verify`。
4. 验证成功才进入主界面。
5. 验证失败或无法连接服务器时，不允许进入软件。

### 运行中心跳

1. 主界面启动后进入心跳循环。
2. 默认每 10 分钟调用 `/api/v1/heartbeat`。
3. 服务端返回授权无效时立即退出。
4. 网络失败时记录距离最后一次成功验证的时间。
5. 连续失败超过 10 小时后退出。

## 代码接入示例

```csharp
var options = new AuthorizationClientOptions
{
    ServerBaseUri = new Uri("https://auth.example.com"),
    ClientVersion = "1.0.0",
    HeartbeatInterval = TimeSpan.FromMinutes(10),
    MaxHeartbeatOutage = TimeSpan.FromHours(10),
};

using var authorization = new AuthorizationManager(options);
StartupAuthorizationResult startup = await authorization.VerifyStartupAsync();
if (startup.RequiresActivation)
{
    AuthorizationApiResult activation = await authorization.ActivateAsync("客户输入的卡密");
    if (!activation.IsAuthorized)
    {
        throw new InvalidOperationException(activation.Message);
    }
}
else if (!startup.Allowed)
{
    throw new InvalidOperationException(startup.Message);
}

_ = Task.Run(() => authorization.RunHeartbeatLoopAsync(status =>
{
    if (status.Fatal)
    {
        Environment.Exit(1);
    }

    return Task.CompletedTask;
}));
```

## 本地保存位置

默认保存到当前用户目录：

```text
%LOCALAPPDATA%\Cdemo\AuthClient\license.json
```

本地文件只用于下次请求服务器时识别授权，不能作为离线授权依据。

## .NET Reactor

见：[`docs/REACTOR_INTEGRATION.md`](docs/REACTOR_INTEGRATION.md)

建议 Reactor 负责：

- Anti Tamper
- Control Flow Obfuscation
- String Encryption
- Resource Encryption
- Anti Debug
- Anti Decompile / Anti ILDASM

授权是否有效由服务器决定，不要把 Master Key、LicenseGen.dll、数据库连接信息或后台账号放进客户端。

## 构建与测试

安装 .NET 8 SDK 后执行：

```powershell
dotnet build C-demo.sln
dotnet run --project tests/AuthClientSdk.Tests/AuthClientSdk.Tests.csproj
```

当前 GPT Actions Gateway 环境没有安装 `dotnet`，所以本次提交无法在 gateway 内执行编译；源码和项目文件按 SDK-style .NET 8 项目生成。
