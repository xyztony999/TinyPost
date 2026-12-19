namespace TinyPost.Core.Utilities;

/// <summary>默认数据目录与数据库路径（兼容 v0.2.0 客户端数据位置：Windows %APPDATA%/tinypost，Linux XDG_CONFIG_HOME 或 ~/.config/tinypost）。</summary>
public static class AppPaths
{
    /// <summary>数据库文件名 tinypost.db。</summary>
    public const string DatabaseFileName = "tinypost.db";

    /// <summary>数据目录覆盖环境变量（测试/便携数据目录用；优先级高于平台默认路径）。</summary>
    public const string DataDirectoryOverrideEnvVar = "TINYPOST_DATA_DIR";

    /// <summary>返回默认数据目录（不创建目录）。设置 TINYPOST_DATA_DIR 时返回该目录。</summary>
    public static string GetDefaultDataDirectory()
    {
        var overridden = Environment.GetEnvironmentVariable(DataDirectoryOverrideEnvVar);
        if (!string.IsNullOrWhiteSpace(overridden))
        {
            return Path.GetFullPath(overridden.Trim());
        }

        if (OperatingSystem.IsWindows())
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (string.IsNullOrEmpty(appData))
            {
                appData = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    "AppData",
                    "Roaming");
            }
            return Path.Combine(appData, "tinypost");
        }

        var xdg = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        if (!string.IsNullOrWhiteSpace(xdg))
        {
            return Path.Combine(xdg, "tinypost");
        }
        var home = Environment.GetEnvironmentVariable("HOME");
        if (string.IsNullOrWhiteSpace(home))
        {
            home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }
        return Path.Combine(home, ".config", "tinypost");
    }

    /// <summary>返回默认数据库完整路径（`.../tinypost/tinypost.db`）。</summary>
    public static string GetDefaultDatabasePath()
    {
        return Path.Combine(GetDefaultDataDirectory(), DatabaseFileName);
    }
}
