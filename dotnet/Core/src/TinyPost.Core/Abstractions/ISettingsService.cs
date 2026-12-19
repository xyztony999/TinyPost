using TinyPost.Core.Models;

namespace TinyPost.Core.Abstractions;

/// <summary>应用设置服务（settings 表 KV）。</summary>
public interface ISettingsService
{
    /// <summary>读取设置（缺失/非法值回退默认 60000 / false / true）。</summary>
    Task<AppSettings> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>校验并保存设置（timeoutMs 1000–300000）。</summary>
    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);
}
