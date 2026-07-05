# .NET Reactor 集成建议

本仓库采用“服务器决定授权是否有效，.NET Reactor 只保护程序”的方案。

## 保护顺序

1. 先正常构建/发布桌面程序。
2. 确认 `authsettings.json` 指向真实 HTTPS 授权服务器。
3. 使用 .NET Reactor 保护发布后的主程序集。
4. 重点保护包含授权逻辑的程序集：
   - `Cdemo.Desktop.exe`
   - `Cdemo.AuthClientSdk.dll`
5. 保护后的产物再交付给客户。

## 推荐开启的 Reactor 功能

按整体方案，第一版建议 Reactor 负责代码保护，而不是负责最终授权判断：

- Anti Tamper
- Control Flow Obfuscation
- String Encryption
- Resource Encryption
- Anti Debug
- Anti ILDASM / Anti Decompile

这些功能用于增加篡改、反编译和定位授权逻辑的成本。

## 不建议启用 Reactor License File 作为主授权

当前授权状态由 Python/FastAPI 授权服务器决定：

- `/api/v1/activate`：首次激活并绑定机器码。
- `/api/v1/verify`：每次启动必须在线验证。
- `/api/v1/heartbeat`：运行中每 10 分钟心跳验证。

因此第一版不要把 Reactor license 文件作为主判断依据，也不要把服务器侧密钥放到客户端。

## 不要放进客户端的内容

- Reactor Master Key。
- LicenseGen.dll。
- 服务器签名私钥。
- 数据库连接信息。
- 后台管理员账号或密码。

## 建议保护的代码路径

授权相关核心代码都在：

```text
src/AuthClientSdk/
src/Cdemo.Desktop/Program.cs
src/Cdemo.Desktop/ActivationForm.cs
src/Cdemo.Desktop/MainForm.cs
```

Reactor 保护时应优先保护这些代码路径产生的程序集，尤其是：

- 启动验证流程。
- 激活流程。
- 心跳失败超过 10 小时退出流程。
- 机器码生成逻辑。

## 命令行集成

.NET Reactor 文档支持命令行保护。实际参数建议使用 Reactor GUI 的 `Command-line -> Generate Command-line` 生成，避免手写参数漏掉保护项。

CI/CD 中可以采用以下流程：

```text
dotnet publish
.NET Reactor protect published assembly
package protected output
```

如果 Reactor 命令行保护失败，构建应直接失败，不要交付未保护程序集。
