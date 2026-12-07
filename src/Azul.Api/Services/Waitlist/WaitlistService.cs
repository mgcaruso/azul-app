using Azul.Api.DTOs.Waitlist;

namespace Azul.Api.Services.Waitlist;

// "Te avisamos cuando abra". No table: the email goes straight to the Brevo list used for the launch email.
public class WaitlistService(IWaitlistSubscriber subscriber) : IWaitlistService
{
    // POST /api/waitlist. Answers the same whether the email was new, already there or sent by a bot,
    // so nobody can find out who signed up.
    public async Task JoinAsync(WaitlistJoinDto dto)
    {
        if (!string.IsNullOrEmpty(dto.Website))
        {
            return;
        }

        await subscriber.SubscribeAsync(dto.Email.Trim().ToLowerInvariant());
    }
}
