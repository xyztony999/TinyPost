# TinyPost Windows 客户端 E2E（WinUI 3）

真实启动 `TinyPost.WinUI.exe`（隔离 `TINYPOST_DATA_DIR` 临时目录，不触碰 `%APPDATA%\tinypost` 用户数据），用 FlaUI UIA3 驱动主流程，并用本地 `HttpListener` mock 目标系统验证变量渲染与 Cookie 罐。

## 运行

```powershell
# 1) 先构建客户端（Debug x64）
dotnet build dotnet/Clients/TinyPost.Clients.sln --nologo

# 2) 运行 E2E（需要交互式 Windows 桌面会话）
dotnet test dotnet/e2e/TinyPost.WinUI.E2E/TinyPost.WinUI.E2E.csproj --nologo
```

- 可指定被测 exe：`$env:TINYPOST_WINUI_EXE = 'D:\...\TinyPost.WinUI.exe'`（默认取 Debug/Release 的 `bin/x64/.../TinyPost.WinUI.exe`）。
- 运行态截图输出到 `profiles/tinypost/workspace/05-reports/e2e-tinypost-client-2026-12-19/`。
- 覆盖：新建集合、POST /login 发送与响应断言、历史落库、提取 token 到环境、保存请求、GET /profile（`Authorization: Bearer {{token}}`）、集合运行（Cookie 罐携带校验）、insecure 警示条、历史清空二次确认（取消保留）、环境编辑器核对、重启后持久化。
- 说明：该工程不在 `dotnet/Clients/TinyPost.Clients.sln` 内，`TinyPost.Clients.sln` 的构建门禁包含 build + 27 个共享表现层单元测试；E2E 依赖桌面会话，单独运行。
