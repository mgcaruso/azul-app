using Azul.Api.DTOs.Waitlist;

namespace Azul.Api.Services.Waitlist;

public interface IWaitlistService
{
    Task JoinAsync(WaitlistJoinDto dto);
}
