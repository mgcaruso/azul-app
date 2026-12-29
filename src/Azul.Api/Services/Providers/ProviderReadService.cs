using Azul.Api.Common.Exceptions;
using Azul.Api.Common.Pagination;
using Azul.Api.Common.Search;
using Azul.Api.DTOs.Catalog;
using Azul.Api.DTOs.Providers;
using Azul.Api.Data;
using Azul.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace Azul.Api.Services.Providers;

// Lecturas de proveedores: listados, detalle, home y búsqueda. No modifica la base.
public class ProviderReadService(AppDbContext dbContext, IConfiguration configuration,ILogger<ProviderReadService> logger) : IProviderReadService
{
    private const int FeaturedLimit = 5;

    // En la base va la key; al front se le devuelve la URL armada con la dirección base.
    private readonly string photoBaseUrl = configuration["Photos:BaseUrl"]
        ?? throw new InvalidOperationException("Falta la configuración Photos:BaseUrl.");

    // GET /api/admin/providers?status=&text=&type=&page=&pageSize=: todos los estados.
    public async Task<PagedResult<AdminProviderListItemDto>> GetAdminListAsync(AdminProviderSearchQuery query)
    {
        return await dbContext.Providers
            .WhereType(query.Type)
            .WhereInStatuses(query.Statuses)
            .WhereUnreviewed(query.Unreviewed)
            .WhereMatchesText(query.Text)
            .OrderByDescending(p => p.CreatedAt)
            .ThenBy(p => p.Id)
            .Select(ProviderProjections.ToAdminListItemDto())
            .PaginateAsync(query);
    }

    // GET /api/admin/providers/duplicates: grupos de proveedores con el mismo celular o el mismo nombre.
    public async Task<List<DuplicateGroupDto>> GetDuplicateGroupsAsync()
    {
        var candidatesDb = await dbContext.Providers.Where(p => dbContext.Providers.Any(p2 => p2.Id != p.Id &&
                (p2.DisplayName.ToLower() == p.DisplayName.ToLower()
                 || (p.Contact.PhoneNumber != null && p.Contact.PhoneNumber == p2.Contact.PhoneNumber)
                 || (p.Contact.CallPhone != null && p.Contact.CallPhone == p2.Contact.CallPhone))))
            .Select(p => new {p.Id, p.DisplayName, p.Contact.PhoneNumber, p.Contact.CallPhone, p.Status, p.CreatedAt}).ToListAsync();
        logger.LogInformation("Duplicados: {Count} candidatos, Ids={Ids}", candidatesDb.Count, candidatesDb.Select(c => c.Id));
        // Un mismo teléfono cuenta igual si está cargado como WhatsApp o como fijo.
        var phoneGroups = candidatesDb
            .SelectMany(p => new[] { p.PhoneNumber, p.CallPhone }
                .Where(n => n is not null)
                .Distinct()
                .Select(n => (Phone: n!, Provider: p)))
            .GroupBy(x => x.Phone, x => x.Provider)
            .Where(g => g.Count() > 1)
            .ToList();
        var nameGroups = candidatesDb
            .GroupBy(p => p.DisplayName.Trim().ToLower())
            .Where(g => g.Count() > 1)
            .ToList();

        var result = new List<DuplicateGroupDto>();


        foreach (var group in phoneGroups)
        {
            result.Add(new DuplicateGroupDto
            {
                Reason = "phone",
                Value = group.Key,
                Providers = group.Select(p => new DuplicateCandidateDto
                {
                    Id = p.Id,
                    DisplayName = p.DisplayName,
                    Status = p.Status,
                    CreatedAt = p.CreatedAt
                }).ToList()
            });
        }
        
        foreach (var group in nameGroups)
        {
            var ids = group.Select(p => p.Id).Order().ToList();

            var same = result.FirstOrDefault(box =>
                box.Providers.Select(p => p.Id).Order().SequenceEqual(ids));

            if (same is not null)
                same.Reason = "both";
            else
                result.Add(new DuplicateGroupDto
                {
                    Reason = "name",
                    Value = group.First().DisplayName,
                    Providers = group.Select(p => new DuplicateCandidateDto
                    {
                        Id = p.Id,
                        DisplayName = p.DisplayName,
                        Status = p.Status,
                        CreatedAt = p.CreatedAt
                    }).ToList()
                });
        }

        return result;
    }

    // GET /api/me/provider: la ficha de la persona que ingresó, en cualquier estado.
    // No recibe un id: se busca por el UserId de la cookie, así nadie puede pedir la ficha de otra persona.
    public async Task<MyProviderDto> GetMineAsync(Guid userId)
    {
        return await dbContext.Providers
                   .Where(p => p.UserId == userId)
                   .Select(ProviderProjections.ToMyDto(
                       photoBaseUrl,
                       DateTime.UtcNow.AddDays(-ProviderProjections.ResolvedSuggestionsDays)))
                   .FirstOrDefaultAsync()
               ?? throw new NotFoundException("provider", userId);
    }

    // GET /api/admin/providers/{id}: cualquier estado, más los posibles duplicados.
    public async Task<AdminProviderDto> GetAdminByIdAsync(int id)
    {
        var provider = await dbContext.Providers
                           .Where(p => p.Id == id)
                           .Select(ProviderProjections.ToAdminDto(photoBaseUrl))
                           .FirstOrDefaultAsync()
                       ?? throw new NotFoundException("provider", id);

        provider.PossibleDuplicates = await FindPossibleDuplicatesAsync(provider);
        return provider;
    }

    // Otros proveedores (cualquier estado, distinto id) con el mismo celular o el mismo nombre.
    // TODO (Guada): consultar dbContext.Providers y proyectar a DuplicateCandidateDto con Reason "phone" o "name".
    private async Task<List<DuplicateCandidateDto>> FindPossibleDuplicatesAsync(AdminProviderDto provider)
    {
        await Task.CompletedTask;
        return [];
    }

    // GET /api/providers/{id}: solo proveedores publicados.
    public async Task<ProviderDto> GetByIdAsync(int id)
    {
        return await dbContext.Providers
                   .Where(p => p.Id == id && p.Status == ProviderStatus.Published)
                   .Select(ProviderProjections.ToDto(photoBaseUrl))
                   .FirstOrDefaultAsync()
               ?? throw new NotFoundException("provider", id);
    }

    // GET /api/providers/{code}: the public ficha, found by the code in its URL.
    public async Task<ProviderDto> GetByPublicCodeAsync(string code)
    {
        return await dbContext.Providers
                   .Where(p => p.PublicCode == code && p.Status == ProviderStatus.Published)
                   .Select(ProviderProjections.ToDto(photoBaseUrl))
                   .FirstOrDefaultAsync()
               ?? throw new NotFoundException("provider", code);
    }


    // GET /api/offerings/{offeringId}/providers?page=&pageSize=
    public async Task<PagedResult<ProviderSummaryDto>> GetByOfferingAsync(int offeringId, PageQuery pageQuery)
    {
        var offeringDb = await dbContext.Offerings.AnyAsync(o => o.Id == offeringId);
        if (!offeringDb)
        {
            throw new NotFoundException("offering", offeringId);
        }

        var providersQuery = GetPublishedProviders()
            .Where(p => p.Offerings.Any(po => po.OfferingId == offeringId));

        return await providersQuery
            .OrderBy(p => p.DisplayName)
            .ThenBy(p => p.Id)
            .Select(ProviderProjections.ToSummaryDto(photoBaseUrl))
            .PaginateAsync(pageQuery);
    }

    // Publicados + filtros de la request. Cada filtro que viene suma un Where ("y").
    // Text: every word of SearchWords has to match (ProviderFilters.WhereMatchesWords).
    private IQueryable<Provider> GetPublishedProvidersFiltered(CatalogSearchQuery query, SearchWords search)
    {
        return GetPublishedProviders()
            .WhereMatchesWords(search)
            .WhereInCategories(query.CategoryIds)
            .WhereType(query.ProviderType);
    }

  
    // GET /api/search: la página de proveedores.
    // Total = todos los que cumplen los filtros de la request; Items ordenados según SortBy y paginados;
    // HasMore = Page * PageSize < Total.
    public async Task<ProviderSearchPageDto> CatalogSearchAsync(CatalogSearchQuery query)
    {
        var search = SearchWords.Parse(query.Text);
        var filteredProviders = GetPublishedProvidersFiltered(query, search);

        // Total de todos los que cumplen los filtros, antes de paginar.
        var total = await filteredProviders.CountAsync();

        // El orden va antes del Select.
        var page = await filteredProviders
            .OrderBySearch(query.SortBy, search)
            .Select(ProviderProjections.ToSummaryDto(photoBaseUrl))
            .PaginateAsync(query);

        return new ProviderSearchPageDto
        {
            Items = page.Items,
            Page = page.Page,
            PageSize = page.PageSize,
            HasMore = page.HasMore,
            Total = total
        };
    }

    private IQueryable<Provider> GetPublishedProviders()
    {
        return dbContext.Providers.Where(p => p.Status == ProviderStatus.Published);
    }

    public async Task<List<ProviderSummaryDto>> GetLatestAsync()
    {
        var providersDb = await GetPublishedProviders()
            .OrderByDescending(p => p.FirstPublishedAt)
            .ThenByDescending(p => p.Id)
            .Take(6)
            .Select(ProviderProjections.ToSummaryDto(photoBaseUrl))
            .ToListAsync();
        return providersDb;
    }

    // Primero los de perfil más completo; si no alcanzan, completa con los de menor puntaje.
    public async Task<List<ProviderSummaryDto>> GetFeaturedAsync()
    {
        var providersDb = await GetPublishedProviders()
            .SortByProfileCompleteness()
            .Take(FeaturedLimit)
            .Select(ProviderProjections.ToSummaryDto(photoBaseUrl))
            .ToListAsync();
        return providersDb;
    }
}
