namespace StudentScore.Api.Models;

/// <summary>统一响应体：code=0 表示成功，非 0 为业务/系统错误码。</summary>
public sealed class ApiResult
{
    public int Code { get; set; }

    public string Message { get; set; } = string.Empty;

    public object? Data { get; set; }

    public static ApiResult Ok(object? data = null, string message = "操作成功") =>
        new() { Code = 0, Message = message, Data = data };

    public static ApiResult Fail(string message, int code = 500) =>
        new() { Code = code, Message = message };
}