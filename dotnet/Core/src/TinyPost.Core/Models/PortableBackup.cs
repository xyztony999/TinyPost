namespace TinyPost.Core.Models;

/// <summary>便携备份文档（kind = tinypost.backup，version = 1）。</summary>
public sealed record PortableBackup(
    int Version,
    string Kind,
    IReadOnlyList<PortableBackupCollection> Collections,
    IReadOnlyList<PortableBackupEnvironment> Environments,
    AppSettings? Settings);
