using Microsoft.Extensions.DependencyInjection;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Audit;
using TaskManagement.Application.Auth;
using TaskManagement.Application.Calendar;
using TaskManagement.Application.Holidays;
using TaskManagement.Application.MyCalendar;
using TaskManagement.Application.Notifications;
using TaskManagement.Application.Rbac;
using TaskManagement.Application.Settings;
using TaskManagement.Application.Teams;
using TaskManagement.Application.Users;

namespace TaskManagement.Application;

public static class DependencyInjection
{
    /// <summary>Registers every use case. The ports they need are registered by Infrastructure and the API.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuditLog, AuditLog>();

        // Sign-in
        services.AddScoped<Login>();
        services.AddScoped<GetMe>();

        // Scheduler
        services.AddScoped<TeamAccess>();
        services.AddScoped<GetCalendarTeams>();
        services.AddScoped<GetCalendar>();
        services.AddScoped<UpdateCalendarDay>();
        services.AddScoped<MovePeople>();
        services.AddScoped<LeaveCover>();
        services.AddScoped<GetLeaveCover>();
        services.AddScoped<AddUnexpectedLeave>();
        services.AddScoped<AddDaysOff>();
        services.AddScoped<RemoveDaysOff>();
        services.AddScoped<AutoAssignBuilder>();
        services.AddScoped<GetAutoAssignPreview>();
        services.AddScoped<AutoAssign>();
        services.AddScoped<ClearMonth>();
        services.AddScoped<FutureAssignments>();

        // My Calendar
        services.AddScoped<GetMyCalendar>();
        services.AddScoped<AddMyEntry>();
        services.AddScoped<UpdateMyEntry>();
        services.AddScoped<DeleteMyEntry>();

        // Notifications
        services.AddScoped<ReminderFeed>();
        services.AddScoped<MarkReminderRead>();
        services.AddScoped<NotificationFeed>();
        services.AddScoped<GetNotifications>();
        services.AddScoped<MarkNotificationRead>();
        services.AddScoped<MarkAllNotificationsRead>();

        // Teams
        services.AddScoped<ListTeams>();
        services.AddScoped<CreateTeam>();
        services.AddScoped<UpdateTeam>();
        services.AddScoped<ArchiveTeam>();
        services.AddScoped<RestoreTeam>();

        // Holidays
        services.AddScoped<ListHolidays>();
        services.AddScoped<GetUsualHolidays>();
        services.AddScoped<CreateHoliday>();
        services.AddScoped<UpdateHoliday>();
        services.AddScoped<DeleteHoliday>();
        services.AddScoped<AddHolidays>();

        // Users
        services.AddScoped<ListUsers>();
        services.AddScoped<GetAssignableRoles>();
        services.AddScoped<CreateUser>();
        services.AddScoped<UpdateUser>();
        services.AddScoped<ResetUserPassword>();
        services.AddScoped<UnlockUser>();

        // Roles
        services.AddScoped<GetRoleMatrix>();
        services.AddScoped<UpdateRoleMatrix>();
        services.AddScoped<CreateRole>();
        services.AddScoped<DeleteRole>();

        // System Config
        services.AddScoped<ListSettings>();
        services.AddScoped<CreateSetting>();
        services.AddScoped<UpdateSettings>();

        // Audit log
        services.AddScoped<ListAuditEntries>();
        services.AddScoped<GetAuditFilters>();

        return services;
    }
}
