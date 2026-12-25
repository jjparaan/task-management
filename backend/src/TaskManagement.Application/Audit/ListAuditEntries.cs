using System.Globalization;
using TaskManagement.Application.Abstractions;
using TaskManagement.Application.Common;
using TaskManagement.Domain.Audit;
using TaskManagement.Domain.Settings;
using Microsoft.EntityFrameworkCore;

namespace TaskManagement.Application.Audit;

/// <summary>
/// The audit log's filters. <c>From</c> and <c>To</c> are Philippine calendar days written <c>yyyy-MM-dd</c>, both inclusive;
/// <c>Role</c> is a stored role name: only entries by accounts that hold it now (the log does not keep the role an entry was
/// made under); <c>Area</c> is one of <see cref="AuditAreas.All"/>; <c>Search</c> matches the summary, target label or actor name.
/// </summary>
public record AuditQuery(string? From, string? To, string? ActorId, string? Role, string? Area, string? Search, int Page = 1, int? PageSize = null,
    string? Sort = null, string? Dir = null);

/// <summary>
/// One page of audit entries, newest first unless asked otherwise, narrowed by whichever filters are given. The page size is a setting.
/// </summary>
public sealed class ListAuditEntries(IAppDbContext db, ITextSearch search, IIdentityService identity, ISystemSettings settings)
{
    private static readonly string[] SortColumns = ["at", "area", "details", "by"];
    private const string DateFormat = "yyyy-MM-dd";
    public const string DateInvalid = "Date is invalid.";
    public const string AreaInvalid = "Area is invalid.";
    public const string RoleInvalid = "Role is invalid.";

    public async Task<Result<PagedResult<AuditEntryDto>>> ExecuteAsync(AuditQuery request)
    {
        var errors = new ValidationErrors();
        var from = ParseDay(request.From, "from", errors);
        var to = ParseDay(request.To, "to", errors);

        string? area = null;
        if (!string.IsNullOrWhiteSpace(request.Area))
        {
            area = AuditAreas.All.FirstOrDefault(a => a.Equals(request.Area.Trim(), StringComparison.OrdinalIgnoreCase));
            if (area is null) errors.Add("area", AreaInvalid);
        }

        string? role = null;
        if (!string.IsNullOrWhiteSpace(request.Role))
        {
            role = (await identity.ListRoleNamesAsync()).FirstOrDefault(r => r.Equals(request.Role.Trim(), StringComparison.OrdinalIgnoreCase));
            if (role is null) errors.Add("role", RoleInvalid);
        }
        var sort = Sorting.Parse(request.Sort, request.Dir, SortColumns, errors);
        if (errors.Any) return errors;

        var (page, pageSize) = Paging.Normalize(request.Page, request.PageSize, settings.GetInt(SettingNames.AuditPageSize));

        var query = db.AuditEntries.AsNoTracking().AsQueryable();
        if (StartOf(from) is { } start) query = query.Where(a => a.At >= start);
        if (to is { } lastDay && EndOf(lastDay) is { } end) query = query.Where(a => a.At < end);
        if (!string.IsNullOrWhiteSpace(request.ActorId)) query = query.Where(a => a.ActorId == request.ActorId);
        if (role is not null)
        {
            var holders = (await identity.ListUsersAsync())
                .Where(u => u.Roles.Contains(role, StringComparer.OrdinalIgnoreCase)).Select(u => u.Id).ToList();
            query = query.Where(a => a.ActorId != null && holders.Contains(a.ActorId));
        }
        if (area is not null) query = query.Where(a => a.Area == area);
        if (!string.IsNullOrWhiteSpace(request.Search))
            query = search.WhereAnyContains(query, request.Search.Trim(), a => a.Summary, a => a.TargetLabel, a => a.ActorName);

        var total = await query.CountAsync();
        var rows = await Sorted(query, sort)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();
        return new PagedResult<AuditEntryDto>(rows.Select(AuditEntryDto.From).ToList(), total, page, pageSize);
    }

    /// <summary>Equal rows are newest first; an entry with no known user comes last either way.</summary>
    private static IQueryable<AuditEntry> Sorted(IQueryable<AuditEntry> query, SortOrder? sort)
    {
        var desc = sort?.Descending ?? true;
        return sort?.Column switch
        {
            "area" => query.OrderBy(a => a.Area, desc).ThenByDescending(a => a.At).ThenByDescending(a => a.Id),
            "details" => query.OrderBy(a => a.Summary.ToLower(), desc).ThenByDescending(a => a.At).ThenByDescending(a => a.Id),
            "by" => query.OrderBy(a => a.ActorName == null).ThenBy(a => a.ActorName!.ToLower(), desc)
                .ThenByDescending(a => a.At).ThenByDescending(a => a.Id),
            _ => query.OrderBy(a => a.At, desc).ThenBy(a => a.Id, desc),
        };
    }

    /// <summary>Blank is no filter; anything but a real <c>yyyy-MM-dd</c> date adds an error under <paramref name="field"/>.</summary>
    private static DateOnly? ParseDay(string? text, string field, ValidationErrors errors)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (DateOnly.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) return day;
        errors.Add(field, DateInvalid);
        return null;
    }

    /// <summary>Philippine midnight that opens <paramref name="day"/>, as a UTC instant (Npgsql only writes UTC); null when it precedes every possible entry.</summary>
    private static DateTimeOffset? StartOf(DateOnly? day)
    {
        if (day is not { } d) return null;
        var local = d.ToDateTime(TimeOnly.MinValue);
        return local < DateTime.MinValue + PhilippineTime.Offset ? null : new DateTimeOffset(local, PhilippineTime.Offset).ToUniversalTime();
    }

    /// <summary>Philippine midnight that closes <paramref name="day"/> (the next day's start); null when no later instant exists.</summary>
    private static DateTimeOffset? EndOf(DateOnly day) =>
        day == DateOnly.MaxValue ? null : StartOf(day.AddDays(1));
}
