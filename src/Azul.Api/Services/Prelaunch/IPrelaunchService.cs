using Azul.Api.DTOs.Prelaunch;

namespace Azul.Api.Services.Prelaunch;

public interface IPrelaunchService
{
    Task<PrelaunchDto> GetAsync();
}
