using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace TinyPost.WinUI.E2E;

/// <summary>
/// Windows 客户端（WinUI 3）黑盒 E2E：
/// 启动隔离数据目录的真实 exe → 建集合 → 发 POST /login → 响应断言 → 提取 token 到环境 →
/// 保存请求 → 新建 GET /profile（Authorization: Bearer {{token}}）→ 集合运行（校验 Cookie 罐携带）→
/// insecure 警示条 → 历史清空二次确认 → 环境编辑器核对 → 关闭重启后的数据持久化；全程保存运行态截图，
/// 并在动效触发点连拍过渡帧（motion/ 子目录）。另有一个「关闭动效」场景核对即时切换。
/// </summary>
public class WindowsClientE2ETests
{
    private readonly ITestOutputHelper _output;

    public WindowsClientE2ETests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task WinUI_主流程_集合发送提取保存运行与持久化()
    {
        var dataDir = Path.Combine(Path.GetTempPath(), "tinypost-e2e-" + Guid.NewGuid().ToString("N"));
        var outputDir = ResolveOutputDir();
        Directory.CreateDirectory(outputDir);
        _output.WriteLine($"数据目录：{dataDir}");
        _output.WriteLine($"截图目录：{outputDir}");

        await using var server = new MockApiServer();
        _output.WriteLine($"Mock 服务：{server.BaseUrl}");

        using (var session = new WinUiE2ESession(dataDir, outputDir))
        {
            session.Start();
            var dbPath = Path.Combine(dataDir, "tinypost.db");
            WinUiE2ESession.WaitUntil(() => File.Exists(dbPath), TimeSpan.FromSeconds(10), "本地数据库创建");
            session.WaitText("还没有集合");
            session.Capture("01-initial.png");
            Assert.Equal("1", QueryScalar(dbPath, "select count(*) from environments where is_active = 1"));

            // 新建集合（连拍弹层进入帧：ContentDialog 自带的遮罩淡入 / 卡片进入动画）
            session.ClickButton("新建");
            _output.WriteLine($"弹层进入连拍（ms）：" + string.Join(", ", session.CaptureBurst("dialog-open", 3)));
            var createDialog = session.WaitDialog("新建集合");
            var createEdit = session.FindEdits(createDialog).First();
            session.SetEditText(createEdit, "E2E 登录链");
            session.Capture("02-create-collection-dialog.png");
            session.ClickButton("创建", createDialog);
            session.WaitDialogGone("新建集合");
            session.WaitText("E2E 登录链");
            WinUiE2ESession.WaitUntil(() => QueryScalar(dbPath, "select count(*) from collections where name = 'E2E 登录链'") == "1",
                TimeSpan.FromSeconds(10), "集合写入数据库");

            // 发送 POST /login
            session.SetEditText(session.FindEditByPlaceholder("支持变量"), server.BaseUrl + "/login");
            session.SelectMethod("POST");
            session.SelectTab("Body");
            session.SetEditText(session.FindEditByPlaceholder("请求体原文"), "{\"user\":\"e2e\",\"pass\":\"secret\"}");
            session.ClickButton("发送");
            WinUiE2ESession.WaitUntil(() => server.LoginCalls >= 1, TimeSpan.FromSeconds(20), "Mock 收到 /login");
            Assert.Contains("\"user\":\"e2e\"", server.LastLoginBody ?? "");
            session.WaitText("tok-e2e-123", true, TimeSpan.FromSeconds(20));
            session.WaitText("200", true, TimeSpan.FromSeconds(10));
            session.Capture("03-login-response.png");
            WinUiE2ESession.WaitUntil(() => QueryScalar(dbPath, "select count(*) from request_history where url like '%/login' and status = 200") == "1",
                TimeSpan.FromSeconds(10), "登录历史写入数据库");
            var cookies = QueryScalar(dbPath, "select cookies from environments where is_active = 1");
            Assert.Contains("e2e-cookie", cookies);

            // 提取响应 token 到当前环境
            session.ClickButton("提取到变量");
            var extractDialog = session.WaitDialog("提取到变量");
            var extractEdits = session.FindEdits(extractDialog);
            Assert.True(extractEdits.Count >= 2, "提取到变量对话框应有 JSONPath 与变量名两个输入框");
            session.SetEditText(extractEdits[0], "$.token");
            session.SetEditText(extractEdits[1], "token");
            session.Capture("04-extract-dialog.png");
            session.ClickButton("写入当前环境", extractDialog);
            _output.WriteLine($"弹层关闭 + 提示条进入连拍（ms）：" + string.Join(", ", session.CaptureBurst("dialog-close-toast", 3)));
            session.WaitDialogGone("提取到变量");
            WinUiE2ESession.WaitUntil(() => QueryScalar(dbPath, "select variables from environments where is_active = 1").Contains("tok-e2e-123"),
                TimeSpan.FromSeconds(10), "提取结果写入激活环境变量");
            session.Capture("05-after-extract.png");

            // 保存请求为「登录」
            session.ClickButton("保存");
            var saveDialog = session.WaitDialog("另存为请求");
            var saveEdits = session.FindEdits(saveDialog);
            Assert.NotEmpty(saveEdits);
            session.SetEditText(saveEdits[0], "登录");
            session.Capture("06-save-as-dialog.png");
            session.ClickButton("保存", saveDialog);
            session.WaitDialogGone("另存为请求");
            WinUiE2ESession.WaitUntil(() => QueryScalar(dbPath, "select count(*) from saved_requests where name = '登录' and url like '%/login'") == "1",
                TimeSpan.FromSeconds(10), "请求项「登录」写入数据库");
            session.Capture("07-request-saved.png");

            // 新建第二个请求 GET /profile，Headers 增加 Authorization: Bearer {{token}}
            session.SelectMethod("GET");
            session.SetEditText(session.FindEditByPlaceholder("支持变量"), server.BaseUrl + "/profile");
            session.SelectTab("Headers");
            var headerKey = WaitEmptyEdit(session, "Key");
            session.SetEditText(headerKey, "Authorization");
            Thread.Sleep(250);
            var headerValue = WaitEmptyEdit(session, "Value");
            session.SetEditText(headerValue, "Bearer {{token}}");
            session.ClickButton("另存为");
            var saveAsDialog = session.WaitDialog("另存为请求");
            var saveAsEdits = session.FindEdits(saveAsDialog);
            session.SetEditText(saveAsEdits[0], "获取用户");
            session.ClickButton("保存", saveAsDialog);
            session.WaitDialogGone("另存为请求");
            WinUiE2ESession.WaitUntil(() => QueryScalar(dbPath, "select count(*) from saved_requests where name = '获取用户'") == "1",
                TimeSpan.FromSeconds(10), "请求项「获取用户」写入数据库");
            session.Capture("08-second-request-saved.png");

            // 集合运行：登录 → 获取用户，校验变量渲染与 Cookie 罐携带
            session.SelectTab("集合");
            session.ClickButton("运行");
            _output.WriteLine($"运行面板进入连拍（ms）：" + string.Join(", ", session.CaptureBurst("run-panel", 3)));
            WinUiE2ESession.WaitUntil(() => server.ProfileCalls >= 1, TimeSpan.FromSeconds(25), "集合运行触发 /profile");
            Assert.Equal("Bearer tok-e2e-123", server.LastProfileAuthorization);
            Assert.Contains("session=e2e-cookie", server.LastProfileCookie ?? "");
            session.WaitText("运行结果", true, TimeSpan.FromSeconds(10));
            WinUiE2ESession.WaitUntil(() => int.Parse(QueryScalar(dbPath, "select count(*) from request_history")) >= 3,
                TimeSpan.FromSeconds(15), "集合运行写入历史");
            session.Capture("09-collection-run.png");

            // 设置页：insecure 开关与警示条同步；页面切换的过渡帧用屏幕实拍连拍（PrintWindow 抓不准合成器动画）
            session.ClickButton("设置");
            _output.WriteLine($"页面进入连拍（ms）：" + string.Join(", ", session.CaptureBurstScreen("page-in", 9)));
            session.WaitText("更改立即生效，并保存在本机 SQLite。");
            session.Capture("10a-settings-page.png");
            session.SetCheckBox("允许不安全证书", true);
            _output.WriteLine($"警示条进入连拍（ms）：" + string.Join(", ", session.CaptureBurst("banner-in", 3)));
            session.WaitText("已允许不安全证书，TLS 证书校验已关闭——仅建议用于内网自签环境");
            session.Capture("10-insecure-warning.png");
            session.SetCheckBox("允许不安全证书", false);
            session.WaitText("已允许不安全证书，TLS 证书校验已关闭——仅建议用于内网自签环境", present: false);
            session.ClickButton("← 返回工作台");
            _output.WriteLine($"页面返回连拍（ms）：" + string.Join(", ", session.CaptureBurstScreen("page-back", 9)));
            session.WaitText("参与运行");

            // 关于页
            session.ClickButton("关于");
            session.WaitText("WinUI 3 · C# / .NET 8");
            Assert.True(session.HasText("MIT License · © 2026 TinyPost"));
            session.Capture("10c-about-page.png");
            session.ClickButton("← 返回工作台");
            session.WaitText("参与运行");

            // 历史与清空二次确认（取消后历史保留）
            session.SelectTab("历史");
            session.WaitText("/login");
            session.Capture("11-history.png");
            session.ClickButton("清空");
            var confirmDialog = session.WaitDialog("清空历史");
            Assert.True(session.HasText("清空全部历史记录？", confirmDialog));
            session.Capture("12-clear-confirm-dialog.png");
            session.ClickButton("取消", confirmDialog);
            session.WaitDialogGone("清空历史");
            Assert.True(session.HasText("/login"), "取消清空后历史应保留");
            Assert.True(int.Parse(QueryScalar(dbPath, "select count(*) from request_history")) >= 3);

            // 环境编辑器核对提取到的变量
            session.ClickButton("编辑变量");
            var envDialog = session.WaitDialog("编辑环境");
            Assert.True(session.HasText("token", envDialog));
            Assert.True(session.HasText("tok-e2e-123", envDialog));
            session.Capture("13-env-editor.png");
            session.ClickButton("关闭", envDialog);
            session.WaitDialogGone("编辑环境");

            session.Stop();
        }

        // 重启后持久化核对
        using (var relaunched = new WinUiE2ESession(dataDir, outputDir))
        {
            relaunched.Start();
            relaunched.WaitText("E2E 登录链", true, TimeSpan.FromSeconds(15));
            relaunched.WaitText("登录", true, TimeSpan.FromSeconds(10));
            relaunched.WaitText("获取用户", true, TimeSpan.FromSeconds(10));
            relaunched.Capture("14-after-restart.png");
            Assert.Contains("tok-e2e-123", QueryScalar(Path.Combine(dataDir, "tinypost.db"), "select variables from environments where is_active = 1"));
            relaunched.Stop();
        }
    }

    [Fact]
    public void WinUI_动效_关闭动效时页面即时切换()
    {
        var dataDir = Path.Combine(Path.GetTempPath(), "tinypost-e2e-motion-" + Guid.NewGuid().ToString("N"));
        var outputDir = ResolveOutputDir();
        Directory.CreateDirectory(outputDir);
        // 与系统「减少动态效果」等效：所有壳层动效即时完成，只剩状态变化
        using var session = new WinUiE2ESession(dataDir, outputDir, new Dictionary<string, string> { ["TINYPOST_REDUCED_MOTION"] = "1" });
        session.Start();
        session.WaitText("还没有集合");

        session.ClickButton("设置");
        _output.WriteLine($"关闭动效：页面进入连拍（ms）：" + string.Join(", ", session.CaptureBurst("reduced-page-in", 2)));
        session.WaitText("更改立即生效，并保存在本机 SQLite。");
        session.ClickButton("← 返回工作台");
        _output.WriteLine($"关闭动效：页面返回连拍（ms）：" + string.Join(", ", session.CaptureBurst("reduced-page-back", 2)));
        session.WaitText("参与运行");
        session.ClickButton("关于");
        session.WaitText("WinUI 3 · C# / .NET 8");
        session.ClickButton("← 返回工作台");
        session.WaitText("参与运行");
        Assert.True(session.HasText("发送请求后在这里查看响应。"), "关闭动效后页面切换与内容应完整");
        session.Stop();
    }

    private static AutomationElement WaitEmptyEdit(WinUiE2ESession session, string namePart)
    {
        AutomationElement? found = null;
        WinUiE2ESession.WaitUntil(() =>
        {
            foreach (var edit in session.FindEdits())
            {
                var name = WinUiE2ESession.SafeName(edit);
                if (!name.Contains(namePart, StringComparison.Ordinal)) continue;
                string text;
                try
                {
                    text = edit.AsTextBox().Text ?? "";
                }
                catch
                {
                    continue;
                }
                if (string.IsNullOrWhiteSpace(text))
                {
                    found = edit;
                    return true;
                }
            }
            return false;
        }, TimeSpan.FromSeconds(10), $"空白的「{namePart}」输入框");
        return found!;
    }

    private static string QueryScalar(string dbPath, string sql)
    {
        using var connection = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar()?.ToString() ?? "";
    }

    private static string ResolveOutputDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "profiles", "tinypost", "workspace")))
        {
            dir = dir.Parent;
        }
        var root = dir?.FullName ?? AppContext.BaseDirectory;
        return Path.Combine(root, "profiles", "tinypost", "workspace", "05-reports", "e2e-tinypost-client-2026-12-19");
    }
}
