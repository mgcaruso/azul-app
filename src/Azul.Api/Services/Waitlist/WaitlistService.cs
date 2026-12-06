using Azul.Api.Data;
using Azul.Api.DTOs.Waitlist;
using Azul.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Azul.Api.Services.Waitlist;

public class WaitlistService(AppDbContext dbContext) : IWaitlistService
{
    // Date of the privacy text shown next to the form. Change it when that text changes.
    public const string ConsentVersion = "2026-12-06";

    // POST /api/waitlist. Answers the same whether the email was new, already there or sent by a bot,
    // so nobody can find out who signed up.
    public async Task JoinAsync(WaitlistJoinDto dto)
    {
        if (!string.IsNullOrEmpty(dto.Website))
        {
            return;
        }

        var email = dto.Email.Trim().ToLowerInvariant();
        if (await dbContext.WaitlistEntries.AnyAsync(w => w.Email == email))
        {
            return;
        }

        dbContext.WaitlistEntries.Add(new WaitlistEntry
        {
            Email = email,
            ConsentVersion = ConsentVersion,
            CreatedAt = DateTime.UtcNow
        });

        try
        {
            await dbContext.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // The same email arrived twice at the same time: the other request already saved it.
        }
    }

    // GET /api/admin/waitlist: everyone who asked for the email, oldest first.
    public async Task<List<WaitlistEntryDto>> GetAllAsync()
    {
        return await dbContext.WaitlistEntries
            .OrderBy(w => w.CreatedAt)
            .Select(w => new WaitlistEntryDto { Email = w.Email, CreatedAt = w.CreatedAt })
            .ToListAsync();
    }

    // DELETE /api/admin/waitlist: after the launch email is sent (the privacy text promises it).
    public async Task<int> DeleteAllAsync()
    {
        return await dbContext.WaitlistEntries.ExecuteDeleteAsync();
    }
}
