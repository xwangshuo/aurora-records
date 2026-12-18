namespace StudentScore.Domain.Common;

/// <summary>
/// 业务异常：由领域/应用层主动抛出，API 层统一转换为对应 HTTP 状态码与提示信息。
/// </summary>
public class BusinessException : Exception
{
    /// <summary>HTTP 状态码（401 未认证、403 无权限、500 业务校验失败）。</summary>
    public int StatusCode { get; }

    public BusinessException(string message, int statusCode = 500) : base(message)
    {
        StatusCode = statusCode;
    }
}