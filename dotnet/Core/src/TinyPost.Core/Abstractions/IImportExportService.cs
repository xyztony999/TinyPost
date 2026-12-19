using TinyPost.Core.Models;

namespace TinyPost.Core.Abstractions;

/// <summary>导入导出与备份恢复服务。</summary>
public interface IImportExportService
{
    /// <summary>读取文件并解析为导入载荷。</summary>
    Task<ParsedImport> ParseImportFileAsync(string filePath, CancellationToken cancellationToken = default);

    /// <summary>解析 JSON 文本为导入载荷（自动识别便携 JSON / Postman Collection / Postman Environment）。</summary>
    Task<ParsedImport> ParseImportJsonAsync(string rawJson, CancellationToken cancellationToken = default);

    /// <summary>将解析后的导入载荷逐实体落库。</summary>
    Task<ImportApplyResult> ApplyImportAsync(ParsedImport import, CancellationToken cancellationToken = default);

    /// <summary>导出集合为便携集合 JSON 文本。</summary>
    Task<string> ExportCollectionJsonAsync(long collectionId, CancellationToken cancellationToken = default);

    /// <summary>导出环境为便携环境 JSON 文本。</summary>
    Task<string> ExportEnvironmentJsonAsync(ExportEnvironmentInput input, CancellationToken cancellationToken = default);

    /// <summary>保存文本文件（UTF-8 无 BOM，覆盖）。</summary>
    Task SaveTextFileAsync(string destinationPath, string contents, CancellationToken cancellationToken = default);

    /// <summary>保存原始字节文件（覆盖）。</summary>
    Task SaveBytesFileAsync(string destinationPath, ReadOnlyMemory<byte> contents, CancellationToken cancellationToken = default);

    /// <summary>整库备份到目标路径。</summary>
    Task BackupDatabaseAsync(string destinationPath, CancellationToken cancellationToken = default);

    /// <summary>用备份文件覆盖恢复数据库（失败回滚原库，成功后执行兼容迁移）。</summary>
    Task RestoreDatabaseAsync(string sourcePath, CancellationToken cancellationToken = default);
}
