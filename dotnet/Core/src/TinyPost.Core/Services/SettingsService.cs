using System.Globalization;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using TinyPost.Core.Storage;

namespace TinyPost.Core.Services;

/// <summary>设置服务实现：timeoutMs 1000–300000 校验、非法值读取回退默认。</summary>
internal sealed class SettingsService : ISettingsService
{
    private readonly Database _db;

    public SettingsService(Database db)
    {
        _db = db;
    }

    public async Task<AppSettings> GetAsync(CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            return _db.Read(connection =>
            {
                var map = new Dictionary<string, string>(StringComparer.Ordinal);
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT key, value FROM settings";
                    using var reader = command.ExecuteReader();
                    while (reader.Read())
                    {
                        map[reader.GetString(0)] = reader.IsDBNull(1) ? "" : reader.GetString(1);
                    }
                }

                var timeoutMs = AppSettings.Default.TimeoutMs;
                if (map.TryGetValue("timeoutMs", out var rawTimeout) &&
                    double.TryParse(rawTimeout, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) &&
                    double.IsFinite(parsed) &&
                    parsed >= 1000 && parsed <= 300000 &&
                    Math.Floor(parsed) == parsed)
                {
                    timeoutMs = (int)parsed;
                }
                var insecure = map.TryGetValue("insecure", out var rawInsecure) && rawInsecure == "1";
                var followRedirects = !(map.TryGetValue("followRedirects", out var rawFollow) && rawFollow == "0");
                return new AppSettings(timeoutMs, insecure, followRedirects);
            });
        }
        catch (TinyPostException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new TinyPostException(ErrorCodes.DbReadFailed, "数据读取失败，请重试", ex);
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        settings ??= AppSettings.Default;
        if (settings.TimeoutMs < 1000 || settings.TimeoutMs > 300000)
        {
            throw new TinyPostException(ErrorCodes.SettingsTimeoutInvalid, "请求超时必须在 1 到 300 秒之间");
        }
        try
        {
            await _db.WriteAsync<object?>((connection, transaction) =>
            {
                void Upsert(string key, string value)
                {
                    using var command = connection.CreateCommand();
                    command.Transaction = transaction;
                    command.CommandText = "INSERT OR REPLACE INTO settings (key, value) VALUES ($key, $value)";
                    command.Parameters.AddWithValue("$key", key);
                    command.Parameters.AddWithValue("$value", value);
                    command.ExecuteNonQuery();
                }
                Upsert("timeoutMs", settings.TimeoutMs.ToString(CultureInfo.InvariantCulture));
                Upsert("insecure", settings.Insecure ? "1" : "0");
                Upsert("followRedirects", settings.FollowRedirects ? "1" : "0");
                return null;
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (TinyPostException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new TinyPostException(ErrorCodes.DbWriteFailed, "数据保存失败，请重试", ex);
        }
    }
}
