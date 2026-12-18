using System.Text.Json;
using StudentScore.Api.Models;
using StudentScore.Domain.Common;

namespace StudentScore.Api.Infrastructure;

/// <summary>全局异常处理：把业务异常翻译成统一响应，避免把堆栈直接暴露给前端。</summary>
public sealed class ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (BusinessException ex)
        {
            await WriteAsync(context, ex.StatusCode, ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "未处理的异常：{Path}", context.Request.Path);
            await WriteAsync(context, StatusCodes.Status500InternalServerError, "服务器内部错误，请稍后重试。");
        }
    }

    private static async Task WriteAsync(HttpContext context, int statusCode, string message)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json; charset=utf-8";

        var body = ApiResult.Fail(message, statusCode);
        await context.Response.WriteAsync(JsonSerializer.Serialize(body, JsonOptions));
    }
}