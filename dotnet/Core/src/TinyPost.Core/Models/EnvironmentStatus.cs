namespace TinyPost.Core.Models;

/// <summary>环境激活状态（业务枚举池；由 EnvironmentInfo.IsActive 派生，不落库）。</summary>
public enum EnvironmentStatus
{
    Inactive,
    Active,
}
