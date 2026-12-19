namespace TinyPost.Core.Models;

/// <summary>便携集合文档（kind = tinypost.collection，version = 1）。</summary>
public sealed record PortableCollection(
    int Version,
    string Kind,
    string Name,
    IReadOnlyList<PortableRequest> Requests);
