using System.Text.Json;

namespace StudentScore.Api.Infrastructure;

/// <summary>
/// 统一的 JSON 命名策略：先按 camelCase 输出，再把结尾的 ID/IDs 改成 Id/Ids。
/// 这样后端 DTO 可以继续沿用数据库风格的 MajorID/CourseID，而前端拿到的仍是 majorId/courseId，
/// 与 TypeScript 类型定义、Vue 模板保持一致（请求绑定不受影响，JSON 属性名匹配忽略大小写）。
/// </summary>
public sealed class IdCamelCaseNamingPolicy : JsonNamingPolicy
{
    public override string ConvertName(string name)
    {
        var camel = JsonNamingPolicy.CamelCase.ConvertName(name);

        if (camel.EndsWith("IDs", StringComparison.Ordinal))
        {
            return string.Concat(camel.AsSpan(0, camel.Length - 3), "Ids");
        }

        if (camel.EndsWith("ID", StringComparison.Ordinal))
        {
            return string.Concat(camel.AsSpan(0, camel.Length - 2), "Id");
        }

        return camel;
    }
}