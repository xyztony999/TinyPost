# 03 — 代码模板

> 📎 全文级参考示例声明（参考实现）：本文中的项目路径、文件名与标识符仅为参考示例，执行以项目实际为准。

## 1. 解决方案与项目文件

`dotnet/Core/TinyPost.Core.sln` 包含两个项目。可用 `dotnet new sln` / `dotnet new classlib` / `dotnet new xunit` 生成后再按下面要点调整（不要运行会改动仓库外依赖锁的安装命令；`dotnet add package` 仅改本项目 csproj，可用）。

`src/TinyPost.Core/TinyPost.Core.csproj`：

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <LangVersion>12.0</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <RootNamespace>TinyPost.Core</RootNamespace>
    <AssemblyName>TinyPost.Core</AssemblyName>
    <InvariantGlobalization>false</InvariantGlobalization>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.Data.Sqlite" Version="8.0.*" />
  </ItemGroup>
</Project>
```

`tests/TinyPost.Core.Tests/TinyPost.Core.Tests.csproj`：

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <LangVersion>12.0</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <IsPackable>false</IsPackable>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.11.*" />
    <PackageReference Include="xunit" Version="2.9.*" />
    <PackageReference Include="xunit.runner.visualstudio" Version="2.8.*" />
    <PackageReference Include="coverlet.collector" Version="6.0.*" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\src\TinyPost.Core\TinyPost.Core.csproj" />
  </ItemGroup>
</Project>
```

> 版本号取 NuGet 可还原的稳定版本；如还原失败，先确认本机 NuGet 缓存/网络并选择已有版本，不要跳过还原。

## 2. JSON 约定

- 持久化 JSON 列与便携备份使用 **camelCase**、省略 null：

```csharp
public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
};
```

- 枚举按字符串序列化（与旧版 `"GET"`、`"raw"`、`"bearer"` 等字面量一致），使用 `[JsonConverter(typeof(JsonStringEnumConverter))]` 或自定义转换器；注意方法名大小写与原实现一致。
- 未知字段忽略、缺失字段用默认值（与旧 JS 行为兼容）。

## 3. SQLite 存储模板

```csharp
public sealed class Database
{
    private readonly string _path;
    public Database(string path) { _path = path; }

    public SqliteConnection Open()
    {
        var conn = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = _path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false,
        }.ToString());
        conn.Open();
        return conn;
    }

    public T InTransaction<T>(Func<SqliteConnection, SqliteTransaction, T> work)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        try
        {
            var result = work(conn, tx);
            tx.Commit();
            return result;
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }
}
```

- 迁移：`CREATE TABLE IF NOT EXISTS ...` 按 D3 §4 的 5 表定义建表，再对已有库补齐缺失列（等价 `ensureColumn`：检查 `PRAGMA table_info(<table>)`，缺列则 `ALTER TABLE ... ADD COLUMN ...` 并回填 `sort_order`）。
- 事务写操作必须覆盖：环境激活互斥、集合删除级联请求项、请求项重排、备份恢复、环境增改。
- 所有 SQL 用参数化命令，禁止拼接用户输入。

## 4. HTTP 传输模板

- 使用 `SocketsHttpHandler`/`HttpClientHandler`，配置 `AllowAutoRedirect = false`（手动实现重定向链，逐跳记录 `RedirectHop { Status, Url, Location }`，最多 10 跳，303/301/302 的 method 规则与 D3 传输契约一致），总超时用一个 `CancellationTokenSource.CancelAfter(timeoutMs)` 覆盖整条链。
- `insecure=true`：`ServerCertificateCustomValidationCallback = (_,_,_,_) => true`；`insecure=false` 保持系统默认校验。
- 客户端证书：`X509Certificate2(certPath, passphrase)` + 私钥（`CreateFromPemFile` 或 Pfx），挂到 `handler.SslOptions.ClientCertificates`；非 HTTPS 使用 TLS 配置时抛出与契约一致的中文错误。
- 响应：捕获状态码、状态文本、响应头（保持原始键名/大小写策略与 v0.2.0 基线一致）、响应体字节（写响应文本仅在按 Content-Type 判定为文本时；二进制保留原始字节供另存）、耗时、大小、重定向链、`Set-Cookie` 行事件。
- 取消：按 `requestId` 注册 `CancellationTokenSource`，取消时抛出/返回「已取消」；再次发送同 id 时自动取消上一次。
- 错误文案与契约保持一致（如「请填写请求 URL」「URL 无效」「请求超时」「已取消」「文件不存在：…」）。

## 5. 测试模板

- xUnit `[Fact]`/`[Theory]`；每个纯函数模块对应一个 C# 测试类（如 `ContentTypeTests`、`CookiesTests`、`CurlTests`、`JsonPathTests`、`MultipartTests`、`PortableTests`、`RequestMetaTests`、`RequestOrderTests`、`UrlEncodedTests`、`XmlTests`、`VarsTests`、`QueryTests`、`PrepareRequestTests`、`PostmanImportTests`、`ImportFileTests`、`CollectionRunTests`）。
- 用例保持输入/期望值等价于既有 xUnit 用例（`tests/TinyPost.Core.Tests`）；测试不得访问真实网络、不得读写用户目录（用临时目录/内存 SQLite 或临时文件并在 Dispose 清理）。
- 数据兼容测试：用临时目录创建旧 schema 库（按 D3 §4 的 5 表 DDL），验证新实现能读并保持列值；构造 v1 备份 JSON，验证导出/导入往返一致。
