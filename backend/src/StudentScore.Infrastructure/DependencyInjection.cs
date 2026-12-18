using Microsoft.Extensions.DependencyInjection;
using StudentScore.Application.Abstractions;
using StudentScore.Application.Security;
using StudentScore.Domain.Repositories;
using StudentScore.Infrastructure.Export;
using StudentScore.Infrastructure.Persistence;
using StudentScore.Infrastructure.Security;
using SqlSugar;

namespace StudentScore.Infrastructure;

/// <summary>基础设施层依赖注入：在这里把领域仓储接口绑定到 SqlSugar 实现（依赖倒置的落点）。</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString,
        JwtOptions jwtOptions)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("缺少数据库连接串 ConnectionStrings:Default。");
        }

        // 每个 HTTP 请求一个客户端，保证同一个请求内的仓储与工作单元共享连接和事务。
        services.AddScoped<ISqlSugarClient>(_ => SqlSugarFactory.Create(connectionString));

        services.AddScoped<IMajorRepository, MajorRepository>();
        services.AddScoped<IStudentRepository, StudentRepository>();
        services.AddScoped<ICourseRepository, CourseRepository>();
        services.AddScoped<ICourseTeacherRepository, CourseTeacherRepository>();
        services.AddScoped<ICoursePrerequisiteRepository, CoursePrerequisiteRepository>();
        services.AddScoped<ICourseScheduleRepository, CourseScheduleRepository>();
        services.AddScoped<IMajorPlanRepository, MajorPlanRepository>();
        services.AddScoped<IMarkRepository, MarkRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<IAnnouncementRepository, AnnouncementRepository>();
        services.AddScoped<ISystemSettingRepository, SystemSettingRepository>();
        services.AddScoped<IAuditLogRepository, AuditLogRepository>();
        services.AddScoped<ISearchRepository, SearchRepository>();

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddSingleton(jwtOptions);
        services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddScoped<ITranscriptExporter, OpenXmlTranscriptExporter>();
        services.AddScoped<IRosterExporter, OpenXmlRosterExporter>();
        services.AddScoped<IMarkRosterReader, OpenXmlMarkRosterReader>();

        return services;
    }
}