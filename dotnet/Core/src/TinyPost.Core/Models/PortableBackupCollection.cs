namespace TinyPost.Core.Models;

/// <summary>便携备份中的集合条目。</summary>
public sealed record PortableBackupCollection(string Name, IReadOnlyList<PortableRequest> Requests);
