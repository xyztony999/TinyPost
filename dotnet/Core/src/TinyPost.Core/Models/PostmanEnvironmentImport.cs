namespace TinyPost.Core.Models;

/// <summary>Postman Environment 解析结果。</summary>
public sealed record PostmanEnvironmentImport(string Name, IReadOnlyList<VariableItem> Variables);
