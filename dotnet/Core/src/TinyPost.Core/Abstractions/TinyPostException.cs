namespace TinyPost.Core.Abstractions;

/// <summary>业务异常：携带全局唯一错误码与中文用户可读消息（不暴露堆栈与敏感数据）。</summary>
public sealed class TinyPostException : Exception
{
    /// <summary>创建业务异常。</summary>
    /// <param name="code">错误码（TP_&lt;AREA&gt;_&lt;CODE&gt;）。</param>
    /// <param name="message">中文用户可读消息。</param>
    /// <param name="innerException">内部异常（仅调试用，不进入用户文案）。</param>
    public TinyPostException(string code, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Code = code;
    }

    /// <summary>错误码。</summary>
    public string Code { get; }
}
