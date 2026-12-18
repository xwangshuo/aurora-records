using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using StudentScore.Api.Hubs;
using StudentScore.Api.Infrastructure;
using StudentScore.Api.Models;
using StudentScore.Application.Abstractions;
using StudentScore.Application.Security;
using StudentScore.Application.Services;
using StudentScore.Domain.Repositories;
using StudentScore.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

var jwtOptions = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwtOptions.Key) || jwtOptions.Key.Length < 32)
{
    throw new InvalidOperationException("Jwt:Key 未配置或长度不足 32 位，请检查 appsettings.json。");
}

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("缺少数据库连接串 ConnectionStrings:Default。");

// 领域仓储 + 基础设施实现（依赖倒置：API 只认识接口，实现由这里注入）。
builder.Services.AddInfrastructure(connectionString, jwtOptions);

// 应用层服务（业务编排）。
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<MajorService>();
builder.Services.AddScoped<CourseService>();
builder.Services.AddScoped<StudentService>();
builder.Services.AddScoped<TrainingPlanService>();
builder.Services.AddScoped<CourseSelectionService>();
builder.Services.AddScoped<ScheduleService>();
builder.Services.AddScoped<MarkService>();
builder.Services.AddScoped<TranscriptService>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<StudentProfileService>();
builder.Services.AddScoped<CourseStatsService>();
builder.Services.AddScoped<MarkRosterService>();
builder.Services.AddScoped<SearchService>();
builder.Services.AddScoped<AnnouncementService>();
builder.Services.AddScoped<SettingsService>();
builder.Services.AddScoped<AuditService>();
// 登录失败节流（进程内单例）：同一登录名连续失败 5 次锁定 10 分钟。
builder.Services.AddSingleton<LoginAttemptLimiter>();

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        // 后端 DTO 沿用数据库字段名（MajorID/CourseID），输出时统一转换成前端习惯的 majorId/courseId。
        options.JsonSerializerOptions.PropertyNamingPolicy = new IdCamelCaseNamingPolicy();
    });

// 模型校验失败时也返回统一结构，前端只需读取 message。
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var message = context.ModelState.Values
            .SelectMany(value => value.Errors)
            .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage) ? "请求参数不正确。" : error.ErrorMessage)
            .FirstOrDefault() ?? "请求参数不正确。";

        return new BadRequestObjectResult(ApiResult.Fail(message, 400));
    };
});

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            RoleClaimType = "role",
            NameClaimType = "name",
        };

        // SignalR 的 WebSocket 请求无法携带 Authorization 头，约定从查询串 access_token 读取令牌。
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(accessToken) &&
                    context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                {
                    context.Token = accessToken;
                }

                return Task.CompletedTask;
            },

            // 停用/删除账号后旧令牌立即失效：每次鉴权时回查用户是否仍存在且有效。
            OnTokenValidated = async context =>
            {
                var uid = context.Principal?.FindFirst("uid")?.Value;
                if (!long.TryParse(uid, out var userId))
                {
                    context.Fail("令牌缺少有效的用户身份。");
                    return;
                }

                var userRepository = context.HttpContext.RequestServices.GetRequiredService<IUserRepository>();
                var user = await userRepository.GetByIdAsync(userId);
                if (user is null || !user.IsAvailable)
                {
                    context.Fail("账号已被停用或不存在。");
                }
            },
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddSignalR();
builder.Services.AddSingleton<IScoreNotificationPublisher, SignalRScoreNotifier>();
builder.Services.AddSingleton<IAnnouncementPublisher, SignalRAnnouncementNotifier>();
builder.Services.AddCors(options =>
    // 仅放行前端开发地址；生产部署时需按实际域名在此补充（或改为从配置读取）。
    options.AddDefaultPolicy(policy => policy
        .WithOrigins("http://localhost:4000", "http://127.0.0.1:4000")
        .AllowAnyHeader()
        .AllowAnyMethod()));

var app = builder.Build();

app.UseMiddleware<ExceptionMiddleware>();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

// 写操作审计：记录登录与所有 POST/PUT/DELETE 请求（放在鉴权之后、控制器之前，可读取当前用户声明）。
app.UseMiddleware<AuditLogMiddleware>();

app.MapControllers();
app.MapHub<NotificationHub>("/hubs/notification");

app.Run();