using Azul.Api.Common.Launch;
using Azul.Api.Common.Security;
using Azul.Api.Data;
using Azul.Api.DTOs.Metrics;
using Azul.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Azul.Api.Services.Metrics;

public class MetricsService(AppDbContext dbContext, IOptions<LaunchOptions> launchOptions, IMemoryCache cache)
    : IMetricsService
{
    // The panel can be opened many times in a row: the numbers are calculated at most once every 5 minutes per period.
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    private const int WeeksShown = 8;

    // A ficha sent within this time of creating the account counts as one sitting of the signup.
    private static readonly TimeSpan SameDayLimit = TimeSpan.FromHours(24);

    // Argentina has no daylight saving time.
    private static readonly TimeSpan ArgentinaOffset = TimeSpan.FromHours(-3);

    public async Task<AdminMetricsDto> GetAdminMetricsAsync(int? days)
    {
        var dto = await cache.GetOrCreateAsync($"admin-metrics:{days?.ToString() ?? "all"}", entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            return CalculateAsync(days);
        });
        return dto!;
    }

    public async Task<MetricsComparisonDto> GetComparisonAsync(DateTimeOffset since)
    {
        var dto = await cache.GetOrCreateAsync($"admin-metrics-comparison:{since.UtcTicks}", entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            return CalculateComparisonAsync(since.UtcDateTime);
        });
        return dto!;
    }

    private async Task<MetricsComparisonDto> CalculateComparisonAsync(DateTime since)
    {
        var now = DateTime.UtcNow;

        return new MetricsComparisonDto
        {
            GeneratedAt = now,
            Before = await GetCohortAsync(since - (now - since), since),
            After = await GetCohortAsync(since, now)
        };
    }

    private async Task<MetricsCohortDto> GetCohortAsync(DateTime from, DateTime to)
    {
        var adminIds = AdminUserIds();
        var accounts = await dbContext.Users
            .Where(u => !adminIds.Contains(u.Id) && u.CreatedAt >= from && u.CreatedAt < to)
            .Select(u => new
            {
                u.CreatedAt,
                SentAt = u.Provider == null ? (DateTime?)null : u.Provider.CreatedAt
            })
            .ToListAsync();

        var sameDay = accounts
            .Where(a => a.SentAt != null && a.SentAt.Value - a.CreatedAt < SameDayLimit)
            .Select(a => (a.SentAt!.Value - a.CreatedAt).TotalMinutes)
            .ToList();

        return new MetricsCohortDto
        {
            From = from,
            To = to,
            Accounts = accounts.Count,
            WithProvider = accounts.Count(a => a.SentAt != null),
            SameDaySignups = sameDay.Count,
            SameDayPercent = accounts.Count == 0 ? null : sameDay.Count * 100 / accounts.Count,
            MedianSignupMinutes = Median(sameDay)
        };
    }

    private async Task<AdminMetricsDto> CalculateAsync(int? days)
    {
        var now = DateTime.UtcNow;
        var since = days is { } value ? now.AddDays(-value) : DateTime.MinValue;

        var adminIds = AdminUserIds();
        // Fichas loaded by an admin for someone else have no owner and count as real.
        var providers = dbContext.Providers.Where(p => p.UserId == null || !adminIds.Contains(p.UserId.Value));
        var users = dbContext.Users.Where(u => !adminIds.Contains(u.Id));

        return new AdminMetricsDto
        {
            Days = days,
            GeneratedAt = now,
            Summary = await GetSummaryAsync(providers, users, since),
            Attention = await GetAttentionAsync(providers, users, now),
            ByStatus = await GetByStatusAsync(providers, since),
            WeeklyNewProviders = await GetWeeklyAsync(providers, now),
            ThinCategories = await GetThinCategoriesAsync(providers)
        };
    }

    private static async Task<MetricsSummaryDto> GetSummaryAsync(
        IQueryable<Provider> providers, IQueryable<AppUser> users, DateTime since)
    {
        var signupTimes = await providers
            .Where(p => p.UserId != null && p.CreatedAt >= since)
            .Select(p => new { Sent = p.CreatedAt, AccountCreated = p.User!.CreatedAt })
            .ToListAsync();

        var sameDay = signupTimes
            .Select(t => t.Sent - t.AccountCreated)
            .Where(elapsed => elapsed < SameDayLimit)
            .Select(elapsed => elapsed.TotalMinutes)
            .ToList();

        return new MetricsSummaryDto
        {
            NewAccounts = await users.CountAsync(u => u.CreatedAt >= since),
            ProvidersSent = await providers.CountAsync(p => p.CreatedAt >= since),
            ProvidersPublished = await providers.CountAsync(p => p.FirstPublishedAt >= since),
            SameDaySignups = sameDay.Count,
            ReturnedLater = signupTimes.Count - sameDay.Count,
            MedianSignupMinutes = Median(sameDay)
        };
    }

    private async Task<MetricsAttentionDto> GetAttentionAsync(
        IQueryable<Provider> providers, IQueryable<AppUser> users, DateTime now)
    {
        var twoDaysAgo = now.AddDays(-2);
        var weekAgo = now.AddDays(-7);

        return new MetricsAttentionDto
        {
            PendingOverTwoDays = await providers.CountAsync(p =>
                p.Status == ProviderStatus.Pending && p.CreatedAt < twoDaysAgo),
            PendingSuggestions = await dbContext.OfferingSuggestions.CountAsync(s =>
                s.Status == OfferingSuggestionStatus.Pending),
            RecentAccountsWithoutProvider = await users.CountAsync(u =>
                u.CreatedAt >= weekAgo && u.Provider == null)
        };
    }

    private static async Task<ProvidersByStatusDto> GetByStatusAsync(IQueryable<Provider> providers, DateTime since)
    {
        var counts = await providers
            .GroupBy(p => p.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count);

        var publishTimes = await providers
            .Where(p => p.UserId != null && p.FirstPublishedAt != null && p.FirstPublishedAt >= since)
            .Select(p => new { p.CreatedAt, FirstPublishedAt = p.FirstPublishedAt!.Value })
            .ToListAsync();

        return new ProvidersByStatusDto
        {
            Published = counts.GetValueOrDefault(ProviderStatus.Published),
            Pending = counts.GetValueOrDefault(ProviderStatus.Pending),
            Rejected = counts.GetValueOrDefault(ProviderStatus.Rejected),
            Suspended = counts.GetValueOrDefault(ProviderStatus.Suspended),
            Edited = await providers.CountAsync(p => p.Status == ProviderStatus.Published && p.HasUnreviewedChanges),
            MedianHoursToPublish = Median(publishTimes.Select(t => (t.FirstPublishedAt - t.CreatedAt).TotalHours))
        };
    }

    // Weeks with no new fichas are returned with 0, so the chart always has 8 bars.
    private static async Task<List<WeeklyCountDto>> GetWeeklyAsync(IQueryable<Provider> providers, DateTime now)
    {
        var currentWeek = WeekStart(now);
        var firstWeek = currentWeek.AddDays(-7 * (WeeksShown - 1));
        var firstWeekUtc = new DateTime(firstWeek, TimeOnly.MinValue, DateTimeKind.Utc) - ArgentinaOffset;

        var created = await providers
            .Where(p => p.CreatedAt >= firstWeekUtc)
            .Select(p => p.CreatedAt)
            .ToListAsync();

        var byWeek = created.GroupBy(WeekStart).ToDictionary(g => g.Key, g => g.Count());

        return Enumerable.Range(0, WeeksShown)
            .Select(i => firstWeek.AddDays(7 * i))
            .Select(week => new WeeklyCountDto { WeekStart = week, Count = byWeek.GetValueOrDefault(week) })
            .ToList();
    }

    // Same count as the prelaunch page, but for every category below the goal.
    private async Task<List<ThinCategoryDto>> GetThinCategoriesAsync(IQueryable<Provider> providers)
    {
        var rules = launchOptions.Value;
        var excluded = rules.ExcludedCategories;
        var publishedIds = providers.Where(p => p.Status == ProviderStatus.Published).Select(p => p.Id);

        var categories = await dbContext.Categories
            .Where(c => !excluded.Contains(c.Name))
            .Select(c => new
            {
                c.Id,
                c.Name,
                Published = dbContext.ProviderOfferings
                    .Where(po => po.Offering.CategoryId == c.Id && publishedIds.Contains(po.ProviderId))
                    .Select(po => po.ProviderId)
                    .Distinct()
                    .Count()
            })
            .ToListAsync();

        return categories
            .Where(c => c.Published < rules.ProvidersPerCategory)
            .OrderBy(c => c.Published)
            .ThenBy(c => c.Name)
            .Select(c => new ThinCategoryDto
            {
                Id = c.Id,
                Name = c.Name,
                Published = c.Published,
                Goal = rules.ProvidersPerCategory
            })
            .ToList();
    }

    private IQueryable<Guid> AdminUserIds() =>
        from userRole in dbContext.UserRoles
        join role in dbContext.Roles on userRole.RoleId equals role.Id
        where role.Name == AppRoles.Admin
        select userRole.UserId;

    // Monday of the week of this UTC moment, in Argentina time.
    private static DateOnly WeekStart(DateTime utc)
    {
        var date = DateOnly.FromDateTime(utc + ArgentinaOffset);
        return date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
    }

    // Few rows (one per ficha), so it is calculated in memory instead of in SQL.
    private static double? Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToList();
        if (sorted.Count == 0)
        {
            return null;
        }

        var middle = sorted.Count / 2;
        var median = sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
        return Math.Round(median, 1);
    }
}
