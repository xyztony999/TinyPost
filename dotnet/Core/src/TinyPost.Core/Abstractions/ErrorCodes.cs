namespace TinyPost.Core.Abstractions;

/// <summary>全局唯一错误码表（对齐 D3 契约 §3.4.2）。</summary>
public static class ErrorCodes
{
    /// <summary>核心库未初始化，请先调用 InitializeAsync。</summary>
    public const string CoreNotInitialized = "TP_CORE_NOT_INITIALIZED";
    /// <summary>本地数据库初始化失败：{0}。</summary>
    public const string CoreInitFailed = "TP_CORE_INIT_FAILED";
    /// <summary>数据库未初始化。</summary>
    public const string DbNotInitialized = "TP_DB_NOT_INITIALIZED";
    /// <summary>数据保存失败，请重试。</summary>
    public const string DbWriteFailed = "TP_DB_WRITE_FAILED";
    /// <summary>数据读取失败，请重试。</summary>
    public const string DbReadFailed = "TP_DB_READ_FAILED";
    /// <summary>请填写请求 URL。</summary>
    public const string RequestUrlRequired = "TP_REQUEST_URL_REQUIRED";
    /// <summary>URL 无效。</summary>
    public const string RequestUrlInvalid = "TP_REQUEST_URL_INVALID";
    /// <summary>请为「{0}」选择文件。</summary>
    public const string RequestFormFileRequired = "TP_REQUEST_FORM_FILE_REQUIRED";
    /// <summary>multipart 字段名为空。</summary>
    public const string RequestMultipartFieldNameEmpty = "TP_REQUEST_MULTIPART_FIELD_NAME_EMPTY";
    /// <summary>文件不存在：{0}。</summary>
    public const string RequestMultipartFileNotFound = "TP_REQUEST_MULTIPART_FILE_NOT_FOUND";
    /// <summary>multipart boundary 与内容冲突。</summary>
    public const string RequestMultipartBoundaryConflict = "TP_REQUEST_MULTIPART_BOUNDARY_CONFLICT";
    /// <summary>客户端证书仅适用于 https。</summary>
    public const string TlsHttpsOnly = "TP_TLS_HTTPS_ONLY";
    /// <summary>客户端证书需要同时选择 cert 与 key。</summary>
    public const string TlsCertKeyRequired = "TP_TLS_CERT_KEY_REQUIRED";
    /// <summary>证书文件不存在：{0}。</summary>
    public const string TlsCertNotFound = "TP_TLS_CERT_NOT_FOUND";
    /// <summary>私钥文件不存在：{0}。</summary>
    public const string TlsKeyNotFound = "TP_TLS_KEY_NOT_FOUND";
    /// <summary>CA 文件不存在：{0}。</summary>
    public const string TlsCaNotFound = "TP_TLS_CA_NOT_FOUND";
    /// <summary>证书或私钥加载失败：{0}。</summary>
    public const string TlsLoadFailed = "TP_TLS_LOAD_FAILED";
    /// <summary>请求超时。</summary>
    public const string HttpTimeout = "TP_HTTP_TIMEOUT";
    /// <summary>请求失败: {0}。</summary>
    public const string HttpRequestFailed = "TP_HTTP_REQUEST_FAILED";
    /// <summary>重定向 Location 无效。</summary>
    public const string HttpRedirectLocationInvalid = "TP_HTTP_REDIRECT_LOCATION_INVALID";
    /// <summary>文件写入失败：{0}。</summary>
    public const string FileWriteFailed = "TP_FILE_WRITE_FAILED";
    /// <summary>XML 格式化失败：{0}。</summary>
    public const string FormatXmlInvalid = "TP_FORMAT_XML_INVALID";
    /// <summary>响应不是合法 JSON。</summary>
    public const string JsonPathInvalidJson = "TP_JSONPATH_INVALID_JSON";
    /// <summary>变量名为空。</summary>
    public const string JsonPathVariableRequired = "TP_JSONPATH_VARIABLE_REQUIRED";
    /// <summary>JSONPath 为空。</summary>
    public const string JsonPathExpressionRequired = "TP_JSONPATH_EXPRESSION_REQUIRED";
    /// <summary>JSONPath 必须以 $ 开头：{0}。</summary>
    public const string JsonPathBadStart = "TP_JSONPATH_BAD_START";
    /// <summary>JSONPath 语法不支持或无法解析：{0}。</summary>
    public const string JsonPathUnsupportedSyntax = "TP_JSONPATH_UNSUPPORTED_SYNTAX";
    /// <summary>路径 {0} 作用在非对象值上。</summary>
    public const string JsonPathNotObject = "TP_JSONPATH_NOT_OBJECT";
    /// <summary>属性不存在：{0}。</summary>
    public const string JsonPathPropertyNotFound = "TP_JSONPATH_PROPERTY_NOT_FOUND";
    /// <summary>下标 [{0}] 作用在非数组值上。</summary>
    public const string JsonPathNotArray = "TP_JSONPATH_NOT_ARRAY";
    /// <summary>数组下标越界：[{0}]。</summary>
    public const string JsonPathIndexOutOfRange = "TP_JSONPATH_INDEX_OUT_OF_RANGE";
    /// <summary>请填写环境名称。</summary>
    public const string EnvNameRequired = "TP_ENV_NAME_REQUIRED";
    /// <summary>环境名称已存在：{0}。</summary>
    public const string EnvNameDuplicate = "TP_ENV_NAME_DUPLICATE";
    /// <summary>环境不存在。</summary>
    public const string EnvNotFound = "TP_ENV_NOT_FOUND";
    /// <summary>至少保留一个环境。</summary>
    public const string EnvLastGuard = "TP_ENV_LAST_GUARD";
    /// <summary>没有活动环境。</summary>
    public const string EnvNoActive = "TP_ENV_NO_ACTIVE";
    /// <summary>集合名称不能为空。</summary>
    public const string CollectionNameRequired = "TP_COLLECTION_NAME_REQUIRED";
    /// <summary>目标集合不存在。</summary>
    public const string CollectionNotFound = "TP_COLLECTION_NOT_FOUND";
    /// <summary>请求名称不能为空。</summary>
    public const string RequestItemNameRequired = "TP_REQUEST_ITEM_NAME_REQUIRED";
    /// <summary>目标请求项不存在。</summary>
    public const string RequestItemNotFound = "TP_REQUEST_ITEM_NOT_FOUND";
    /// <summary>orderedIds 与集合内请求项不一致。</summary>
    public const string RequestReorderMismatch = "TP_REQUEST_REORDER_MISMATCH";
    /// <summary>集合里没有请求。</summary>
    public const string RunCollectionEmpty = "TP_RUN_COLLECTION_EMPTY";
    /// <summary>没有参与运行的请求。</summary>
    public const string RunNoRequests = "TP_RUN_NO_REQUESTS";
    /// <summary>已有集合运行正在进行。</summary>
    public const string RunAlreadyRunning = "TP_RUN_ALREADY_RUNNING";
    /// <summary>历史记录保存失败。</summary>
    public const string HistorySaveFailed = "TP_HISTORY_SAVE_FAILED";
    /// <summary>请求超时必须在 1 到 300 秒之间。</summary>
    public const string SettingsTimeoutInvalid = "TP_SETTINGS_TIMEOUT_INVALID";
    /// <summary>无法读取导入文件：{0}。</summary>
    public const string ImportFileReadFailed = "TP_IMPORT_FILE_READ_FAILED";
    /// <summary>不是有效的 JSON 文件。</summary>
    public const string ImportInvalidJson = "TP_IMPORT_INVALID_JSON";
    /// <summary>无法识别的导入文件。</summary>
    public const string ImportUnrecognized = "TP_IMPORT_UNRECOGNIZED";
    /// <summary>无法识别为 Postman Collection。</summary>
    public const string ImportPostmanUnrecognized = "TP_IMPORT_POSTMAN_UNRECOGNIZED";
    /// <summary>这是 Postman Environment 文件，请导入 Collection。</summary>
    public const string ImportPostmanIsEnvironment = "TP_IMPORT_POSTMAN_IS_ENVIRONMENT";
    /// <summary>Collection 中没有可导入的请求。</summary>
    public const string ImportPostmanEmpty = "TP_IMPORT_POSTMAN_EMPTY";
    /// <summary>这是 Postman Collection 文件，请作为集合导入。</summary>
    public const string ImportPostmanEnvIsCollection = "TP_IMPORT_POSTMAN_ENV_IS_COLLECTION";
    /// <summary>无法识别为 Postman Environment。</summary>
    public const string ImportPostmanEnvUnrecognized = "TP_IMPORT_POSTMAN_ENV_UNRECOGNIZED";
    /// <summary>不是有效的 JSON。</summary>
    public const string ImportPortableInvalidJson = "TP_IMPORT_PORTABLE_INVALID_JSON";
    /// <summary>缺少 version。</summary>
    public const string ImportPortableVersionMissing = "TP_IMPORT_PORTABLE_VERSION_MISSING";
    /// <summary>不支持的文件版本：{0}（当前仅支持 1）。</summary>
    public const string ImportPortableVersionUnsupported = "TP_IMPORT_PORTABLE_VERSION_UNSUPPORTED";
    /// <summary>无法识别的 kind。</summary>
    public const string ImportPortableKindUnknown = "TP_IMPORT_PORTABLE_KIND_UNKNOWN";
    /// <summary>{0}（便携 JSON 字段校验失败）。</summary>
    public const string ImportPortableFieldInvalid = "TP_IMPORT_PORTABLE_FIELD_INVALID";
    /// <summary>请输入 curl 命令。</summary>
    public const string ImportCurlEmpty = "TP_IMPORT_CURL_EMPTY";
    /// <summary>请粘贴 curl 命令。</summary>
    public const string ImportCurlNotCurl = "TP_IMPORT_CURL_NOT_CURL";
    /// <summary>curl 命令语法错误：{0}。</summary>
    public const string ImportCurlSyntax = "TP_IMPORT_CURL_SYNTAX";
    /// <summary>不支持的 curl 参数：{0}。</summary>
    public const string ImportCurlUnsupportedOption = "TP_IMPORT_CURL_UNSUPPORTED_OPTION";
    /// <summary>参数 {0} 缺少取值。</summary>
    public const string ImportCurlOptionValueRequired = "TP_IMPORT_CURL_OPTION_VALUE_REQUIRED";
    /// <summary>curl 中没有 URL。</summary>
    public const string ImportCurlNoUrl = "TP_IMPORT_CURL_NO_URL";
    /// <summary>curl 中出现多个 URL。</summary>
    public const string ImportCurlMultipleUrls = "TP_IMPORT_CURL_MULTIPLE_URLS";
    /// <summary>{0}（冲突选项）。</summary>
    public const string ImportCurlConflict = "TP_IMPORT_CURL_CONFLICT";
    /// <summary>{0}（不支持的语法）。</summary>
    public const string ImportCurlUnsupportedSyntax = "TP_IMPORT_CURL_UNSUPPORTED_SYNTAX";
    /// <summary>{0}（无效参数）。</summary>
    public const string ImportCurlInvalidArg = "TP_IMPORT_CURL_INVALID_ARG";
    /// <summary>不支持的方法：{0}。</summary>
    public const string ImportMethodUnsupported = "TP_IMPORT_METHOD_UNSUPPORTED";
    /// <summary>备份文件不存在。</summary>
    public const string BackupNotFound = "TP_BACKUP_NOT_FOUND";
    /// <summary>该文件不是有效的 TinyPost 数据库备份。</summary>
    public const string BackupInvalid = "TP_BACKUP_INVALID";
    /// <summary>恢复失败：{0}。</summary>
    public const string BackupRestoreFailed = "TP_BACKUP_RESTORE_FAILED";
}
