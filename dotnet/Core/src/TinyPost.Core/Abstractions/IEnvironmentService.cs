using TinyPost.Core.Models;

namespace TinyPost.Core.Abstractions;

/// <summary>环境与执行上下文服务（CRUD、激活切换、变量渲染、Cookie 罐）。</summary>
public interface IEnvironmentService
{
    /// <summary>按 id 升序列出环境。</summary>
    Task<IReadOnlyList<EnvironmentInfo>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>环境表为空时创建默认环境「本地」并激活，返回环境列表。</summary>
    Task<IReadOnlyList<EnvironmentInfo>> EnsureDefaultEnvironmentAsync(CancellationToken cancellationToken = default);

    /// <summary>返回当前激活环境；无则 null。</summary>
    Task<EnvironmentInfo?> GetActiveAsync(CancellationToken cancellationToken = default);

    /// <summary>切换激活环境（全局唯一，事务先清后置）。</summary>
    Task SetActiveAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>新增或更新环境，返回环境 id。</summary>
    Task<long> SaveAsync(SaveEnvironmentInput input, CancellationToken cancellationToken = default);

    /// <summary>删除环境（至少保留一个；删除激活环境后自动接替激活）。</summary>
    Task DeleteAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>用激活环境变量渲染模板。</summary>
    Task<string> RenderTemplateAsync(string template, CancellationToken cancellationToken = default);

    /// <summary>读取指定环境的 Cookie 罐。</summary>
    Task<CookieJar> GetCookieJarAsync(long environmentId, CancellationToken cancellationToken = default);

    /// <summary>保存指定环境的 Cookie 罐并返回更新后的环境。</summary>
    Task<EnvironmentInfo> SaveCookieJarAsync(long environmentId, CookieJar cookies, CancellationToken cancellationToken = default);
}
