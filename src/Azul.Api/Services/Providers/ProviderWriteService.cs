using Azul.Api.Common.Exceptions;
using Azul.Api.Data;
using Azul.Api.Data.Configurations;
using Azul.Api.DTOs.Providers;
using Azul.Api.Entities;
using Azul.Api.Services.Images;
using Azul.Api.Services.Notifications;
using Azul.Api.Services.Suggestions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Azul.Api.Services.Providers;

// Escrituras de proveedores: alta, edición y baja, con sus controles contra la base.
public class ProviderWriteService(
    AppDbContext dbContext,
    IPhoneHasher phoneHasher,
    IImageStorage imageStorage,
    IConfiguration configuration,
    IProviderNotifier providerNotifier,
    ILogger<ProviderWriteService> logger) : IProviderWriteService
{
    private const string InstagramUniqueIndex = "IX_ProviderContacts_InstagramUsername";
    private const string UserIdUniqueIndex = "IX_Providers_UserId";
    // En la base va la key; al front se le devuelve la URL armada con la dirección base.
    private readonly string photoBaseUrl = configuration["Photos:BaseUrl"]
        ?? throw new InvalidOperationException("Falta la configuración Photos:BaseUrl.");

    // POST /api/providers
    public async Task<ProviderDto> CreateAsync(Guid userId, ProviderSaveDto providerSaveDto)
    {
        ProviderSaveDtoNormalizer.Normalize(providerSaveDto);

        await EnsureHasNoProvider(userId);

        var offeringIds = providerSaveDto.OfferingIds.Distinct().ToList();
        await EnsureOfferingsExist(offeringIds);
        await EnsureInstagramIsFree(providerSaveDto.InstagramUsername);

        var now = DateTime.UtcNow;
        var provider = new Provider
        {
            DisplayName = string.Empty,
            Contact = new ProviderContact(),
            Status = ProviderStatus.Pending,
            CreatedAt = now,
            UpdatedAt = now,
            Offerings = offeringIds.Select(id => new ProviderOffering { OfferingId = id, CreatedAt = now }).ToList(),
            UserId = userId
        };
        ApplyFields(provider, providerSaveDto);
        SyncSuggestions(provider, providerSaveDto.SuggestedServices, now);

        // Se guarda junto con el Provider: un solo SaveChanges, una sola transacción.
        provider.Consents.Add(new ProviderConsent
        {
            PhoneHash = HashConsentPhone(provider),
            UserId = userId,
            AcceptedAt = now
        });

        dbContext.Add(provider);
        await SaveChangesCatchingDuplicates();

        // Solo ids y tipo: sin celular ni nombre.
        logger.LogInformation("Alta creada: Id={ProviderId}, Tipo={ProviderType}", provider.Id, provider.Type);

        await NotifySafelyAsync("new ficha", provider.Id,
            () => providerNotifier.SendNewProviderAsync(new NewProviderNotice(provider.Id, provider.DisplayName)));

        return await LoadByIdAsync(provider.Id);
    }

    // PUT /api/admin/providers/{id}: an admin edit does not mark the ficha as edited.
    public Task UpdateAsync(int id, ProviderSaveDto providerSaveDto)
    {
        return UpdateAsync(id, providerSaveDto, markUnreviewed: false);
    }

    private async Task UpdateAsync(int id, ProviderSaveDto providerSaveDto, bool markUnreviewed)
    {
        ProviderSaveDtoNormalizer.Normalize(providerSaveDto);

        var provider = await dbContext.Providers
                           .Include(p => p.Offerings)
                           .Include(p => p.Contact)
                           .Include(p => p.Consents.Where(c => c.RevokedAt == null))
                           .Include(p => p.OfferingSuggestions.Where(s => s.Status == OfferingSuggestionStatus.Pending))
                           .FirstOrDefaultAsync(p => p.Id == id)
                       ?? throw new NotFoundException("provider", id);

        var offeringIds = providerSaveDto.OfferingIds.Distinct().ToList();
        // A public ficha must keep at least one service from the catalog: suggestions alone do not count until an admin resolves them.
        if (provider.Status == ProviderStatus.Published && offeringIds.Count == 0)
        {
            throw ValidationFailedException.ForField("offeringIds", "A published ficha needs at least one service from the catalog.");
        }

        await EnsureOfferingsExist(offeringIds);
        await EnsureInstagramIsFree(providerSaveDto.InstagramUsername, excludeId: id);

        var now = DateTime.UtcNow;
        ApplyFields(provider, providerSaveDto);
        provider.UpdatedAt = now;
        if (markUnreviewed)
        {
            provider.HasUnreviewedChanges = true;
        }
        RenewConsentIfPhoneChanged(provider, now);
        SyncSuggestions(provider, providerSaveDto.SuggestedServices, now);

        provider.Offerings.RemoveAll(po => !offeringIds.Contains(po.OfferingId));
        var currentIds = provider.Offerings.Select(po => po.OfferingId).ToList();
        provider.Offerings.AddRange(offeringIds
            .Except(currentIds)
            .Select(offeringId => new ProviderOffering { OfferingId = offeringId, CreatedAt = now }));

        await SaveChangesCatchingDuplicates();
    }

    // DELETE /api/admin/providers/{id} and DELETE /api/me/provider
    public async Task DeleteAsync(int id)
    {
        // Read before deleting: the photo file moves to deleted/ once the row is gone.
        var photoKey = await dbContext.Providers
            .Where(p => p.Id == id)
            .Select(p => p.PhotoKey)
            .FirstOrDefaultAsync();

        // Revoke and delete in one transaction: either both happen or neither does.
        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        // Pending suggestions of a deleted ficha would still be counted for the admin; resolved ones stay as a record.
        await dbContext.OfferingSuggestions
            .Where(s => s.ProviderId == id && s.Status == OfferingSuggestionStatus.Pending)
            .ExecuteDeleteAsync();

        // The consent row is kept as a record (its ProviderId becomes NULL), so it must show it is no longer in force.
        await dbContext.ProviderConsents
            .Where(c => c.ProviderId == id && c.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.RevokedAt, DateTime.UtcNow));

        var deletedRows = await dbContext.Providers
            .Where(p => p.Id == id)
            .ExecuteDeleteAsync();

        if (deletedRows == 0)
        {
            throw new NotFoundException("provider", id);
        }

        await transaction.CommitAsync();
        logger.LogInformation("Ficha {ProviderId} borrada", id);

        if (photoKey is not null)
        {
            await imageStorage.ArchiveQuietlyAsync(photoKey, logger);
        }
    }

    // PUT /api/me/provider: the owner edits their ficha. Published stays published and Pending stays Pending.
    // Suspended and Rejected are read-only for the owner.
    public async Task UpdateMineAsync(Guid userId, ProviderSaveDto providerSaveDto)
    {
        var mine = await GetMineIdAndStatusAsync(userId);

        if (mine.Status is not (ProviderStatus.Pending or ProviderStatus.Published))
        {
            throw new ConflictException(InvalidStatusTransitionCode, GetInvalidStatusMessage("editar", mine.Status));
        }

        // On a published ficha the change is public right away, so the admin gets it in "Editadas" to look at later.
        await UpdateAsync(mine.Id, providerSaveDto, markUnreviewed: mine.Status == ProviderStatus.Published);
    }

    // DELETE /api/me/provider: the owner removes their ficha. Allowed in any status (right to erasure, ley 25.326).
    public async Task DeleteMineAsync(Guid userId)
    {
        var mine = await GetMineIdAndStatusAsync(userId);
        await DeleteAsync(mine.Id);
    }

    private async Task<(int Id, ProviderStatus Status)> GetMineIdAndStatusAsync(Guid userId)
    {
        var mine = await dbContext.Providers
            .Where(p => p.UserId == userId)
            .Select(p => new { p.Id, p.Status })
            .FirstOrDefaultAsync()
            ?? throw new NotFoundException("provider", userId);

        return (mine.Id, mine.Status);
    }

    private const string InvalidStatusTransitionCode = "invalid_status_transition";

    // POST /api/admin/providers/{id}/publish: se puede publicar desde Pending o Suspended.
    public async Task PublishAsync(int id)
    {
        var providerDb = await GetProviderByIdAsync(id);

        if (providerDb.Status is not (ProviderStatus.Pending or ProviderStatus.Suspended))
        {
            var message = GetInvalidStatusMessage("publicar", providerDb.Status);
            throw new ConflictException(InvalidStatusTransitionCode, message);
        }

        await EnsureCanBePublishedAsync(providerDb.Id);

        // Only the first publication emails the owner; publishing again after a suspension does not.
        var isFirstPublication = providerDb.FirstPublishedAt is null;
        var now = DateTime.UtcNow;
        providerDb.Status = ProviderStatus.Published;
        providerDb.FirstPublishedAt ??= now;
        providerDb.UpdatedAt = now;
        // The admin just reviewed the whole ficha (photo included) to publish it.
        providerDb.HasUnreviewedChanges = false;
        await dbContext.SaveChangesAsync();
        logger.LogInformation("Ficha {ProviderId} publicada", id);

        if (isFirstPublication)
        {
            await NotifySafelyAsync("ficha published", id, () => SendProviderPublishedAsync(providerDb));
        }
    }

    // The owner signed in with Google, so their email is on their user. Fichas without a user (dev seed) get no email.
    private async Task SendProviderPublishedAsync(Provider provider)
    {
        var owner = await dbContext.Users
            .Where(u => u.Id == provider.UserId)
            .Select(u => new { u.Email, u.DisplayName })
            .FirstOrDefaultAsync();

        if (string.IsNullOrWhiteSpace(owner?.Email))
        {
            logger.LogWarning("Email 'ficha published' not sent for provider {ProviderId}: it has no owner email",
                provider.Id);
            return;
        }

        // Individual fichas greet by their first name; the others by the first name on the Google account.
        var name = provider.FirstName
                   ?? owner.DisplayName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()
                   ?? provider.DisplayName;

        await providerNotifier.SendProviderPublishedAsync(new ProviderPublishedNotice(
            provider.Id, owner.Email, name, provider.DisplayName, provider.PublicCode));
    }

    // Emails run after the change is saved and must never undo it or turn it into an error: a failure is only logged
    // (the admin can then write to the person by hand). That is why every exception is caught here.
    private async Task NotifySafelyAsync(string kind, int providerId, Func<Task> send)
    {
        try
        {
            await send();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Email '{Kind}' for provider {ProviderId} could not be sent", kind, providerId);
        }
    }

    // POST /api/admin/providers/{id}/mark-reviewed: the admin looked at an edited ficha and it is fine.
    public async Task MarkReviewedAsync(int id)
    {
        var updatedRows = await dbContext.Providers
            .Where(p => p.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.HasUnreviewedChanges, false));

        if (updatedRows == 0)
        {
            throw new NotFoundException("provider", id);
        }
    }

    // A ficha with suggestions nobody resolved yet cannot go public, and neither can one left with no services
    // (for example when its only suggestion was dismissed).
    private async Task EnsureCanBePublishedAsync(int providerId)
    {
        if (await dbContext.OfferingSuggestions.AnyAsync(s =>
                s.ProviderId == providerId && s.Status == OfferingSuggestionStatus.Pending))
        {
            throw OfferingSuggestionErrors.UnresolvedSuggestions();
        }

        if (!await dbContext.ProviderOfferings.AnyAsync(po => po.ProviderId == providerId))
        {
            throw OfferingSuggestionErrors.NoOfferings();
        }
    }

    // POST /api/admin/providers/{id}/suspend: solo se suspenden perfiles Published.
    public async Task SuspendAsync(int id)
    {
        var providerDb = await GetProviderByIdAsync(id);

        if (providerDb.Status != ProviderStatus.Published)
        {
            var message = GetInvalidStatusMessage("suspender", providerDb.Status);
            throw new ConflictException(InvalidStatusTransitionCode, message);
        }

        providerDb.Status = ProviderStatus.Suspended;
        providerDb.UpdatedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync();
        logger.LogInformation("Ficha {ProviderId} suspendida", id);
    }

    // POST /api/admin/providers/{id}/reject: solo se rechazan perfiles Pending.
    public async Task RejectAsync(int id)
    {
        var providerDb = await GetProviderByIdAsync(id);

        if (providerDb.Status != ProviderStatus.Pending)
        {
            var message = GetInvalidStatusMessage("rechazar", providerDb.Status);
            throw new ConflictException(InvalidStatusTransitionCode, message);
        }

        var now =  DateTime.UtcNow;
        providerDb.Status = ProviderStatus.Rejected;
        providerDb.UpdatedAt = now;
        await dbContext.SaveChangesAsync();
        logger.LogInformation("Ficha {ProviderId} rechazada", id);
    }

    private async Task<Provider> GetProviderByIdAsync(int id)
    {
        return await dbContext.Providers.FirstOrDefaultAsync(p => p.Id == id)
               ?? throw new NotFoundException("provider", id);
    }

    private static string GetInvalidStatusMessage(string action, ProviderStatus status)
    {
        return $"No se puede {action} un provider con status: {status}";
    }

    // Sin filtrar por estado: para devolver el proveedor recién creado (queda Pending).
    private async Task<ProviderDto> LoadByIdAsync(int id)
    {
        return await dbContext.Providers
                   .Where(p => p.Id == id)
                   .Select(ProviderProjections.ToDto(photoBaseUrl))
                   .FirstOrDefaultAsync()
               ?? throw new NotFoundException("provider", id);
    }

    // The consent is signed with the phone the provider has: WhatsApp or, if only a landline was given, the landline.
    private string HashConsentPhone(Provider provider)
        => phoneHasher.Hash(provider.Contact.PhoneNumber ?? provider.Contact.CallPhone!);

    // A consent belongs to a phone number. If an edit changes that number, the old consent is revoked and a new one is
    // recorded (the PUT requires AcceptedTerms, so the new number was accepted too). Expects the active consent loaded.
    private void RenewConsentIfPhoneChanged(Provider provider, DateTime now)
    {
        var newHash = HashConsentPhone(provider);
        var current = provider.Consents.SingleOrDefault();

        // Consents created before UserId existed get linked to the account the next time the owner edits.
        if (current is not null)
        {
            current.UserId ??= provider.UserId;
        }

        if (current?.PhoneHash == newHash)
        {
            return;
        }

        if (current is not null)
        {
            current.RevokedAt = now;
        }

        provider.Consents.Add(new ProviderConsent { PhoneHash = newHash, UserId = provider.UserId, AcceptedAt = now });
    }

    // Copia los datos del request (ya normalizado y validado) al Provider.
    private static void ApplyFields(Provider provider, ProviderSaveDto dto)
    {
        var type = dto.Type!.Value;
        var isIndividual = type == ProviderType.Individual;

        provider.Type = type;
        provider.FirstName = isIndividual ? dto.FirstName : null;
        provider.LastName = isIndividual ? dto.LastName : null;
        provider.DisplayName = isIndividual ? $"{dto.FirstName} {dto.LastName}" : dto.DisplayName!;
        provider.Description = dto.Description;
        // PhotoKey is not touched here: only the photo upload endpoint writes it.
        provider.Contact.PhoneNumber = dto.PhoneNumber;
        provider.Contact.CallPhone = dto.CallPhone;
        provider.Contact.InstagramUsername = dto.InstagramUsername;
        provider.Contact.ExtraUrl = dto.ExtraUrl;
        provider.Address = dto.Address;
        provider.Hours = dto.Hours;
    }

    // Makes the pending suggestions of the ficha match the request (already normalized, without repeats). Null leaves them
    // as they are. The ones that stay are kept untouched, resolved ones are never changed. Expects the pending ones loaded.
    private void SyncSuggestions(Provider provider, List<string>? suggestedServices, DateTime now)
    {
        if (suggestedServices is null)
        {
            return;
        }

        var requested = suggestedServices
            .Select(text => (Text: text, Normalized: OfferingSuggestionText.Normalize(text)))
            .ToList();
        var requestedKeys = requested.Select(r => r.Normalized).ToHashSet();

        // Deleted explicitly: taking them out of the collection would only clear their ProviderId and leave them loose.
        var removed = provider.OfferingSuggestions
            .Where(s => s.Status == OfferingSuggestionStatus.Pending && !requestedKeys.Contains(s.NormalizedText))
            .ToList();
        dbContext.OfferingSuggestions.RemoveRange(removed);
        provider.OfferingSuggestions.RemoveAll(removed.Contains);

        var pendingKeys = provider.OfferingSuggestions
            .Where(s => s.Status == OfferingSuggestionStatus.Pending)
            .Select(s => s.NormalizedText)
            .ToHashSet();
        foreach (var (text, normalized) in requested.Where(r => !pendingKeys.Contains(r.Normalized)))
        {
            provider.OfferingSuggestions.Add(new OfferingSuggestion
            {
                Text = text,
                NormalizedText = normalized,
                UserId = provider.UserId,
                Status = OfferingSuggestionStatus.Pending,
                CreatedAt = now
            });
        }
    }

    private async Task EnsureInstagramIsFree(string? instagramUsername, int? excludeId = null)
    {
        if (instagramUsername is null)
        {
            return;
        }

        if (await dbContext.ProviderContacts.AnyAsync(c => c.ProviderId != excludeId && c.InstagramUsername == instagramUsername))
        {
            throw DuplicateInstagram();
        }
    }

    // Los índices únicos atajan lo que las consultas previas no ven cuando llegan dos pedidos a la vez.
    private async Task SaveChangesCatchingDuplicates()
    {
        try
        {
            await dbContext.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           {
                                               SqlState: PostgresErrorCodes.UniqueViolation,
                                               ConstraintName: InstagramUniqueIndex
                                           })
        {
            throw DuplicateInstagram();
        }
        
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           {
                                               SqlState: PostgresErrorCodes.UniqueViolation,
                                               ConstraintName: OfferingSuggestionConfiguration.PendingPerProviderIndex
                                           })
        {
            throw OfferingSuggestionErrors.DuplicateSuggestion();
        }

        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           {
                                               SqlState: PostgresErrorCodes.UniqueViolation,
                                               ConstraintName: UserIdUniqueIndex
                                           })
        {
  
            logger.LogWarning("Alta duplicada atajada por el índice {Index}", UserIdUniqueIndex);
            throw ProviderAlreadyExists();
        }
    }

    private static ConflictException DuplicateInstagram()
        => new("duplicate_instagram", "Ya hay un proveedor con ese usuario de Instagram.", "instagramUsername");

    private static ConflictException ProviderAlreadyExists()
        => new("provider.already_exists", "Ya tenés una ficha creada.");

    private async Task EnsureOfferingsExist(List<int> offeringIds)
    {
        var existingIds = await dbContext.Offerings
            .Where(o => offeringIds.Contains(o.Id))
            .Select(o => o.Id)
            .ToListAsync();

        var missing = offeringIds.Except(existingIds).ToList();
        if (missing.Count > 0)
        {
            throw ValidationFailedException.ForField("offeringIds", $"No existen los servicios: {string.Join(", ", missing)}.");
        }
    }

    private async Task EnsureHasNoProvider(Guid userId)
    {
        var hasProvider = await dbContext.Providers.AnyAsync(p => p.UserId == userId);
        if (hasProvider)
        {
            throw ProviderAlreadyExists();
        }
    }
    
    
}
