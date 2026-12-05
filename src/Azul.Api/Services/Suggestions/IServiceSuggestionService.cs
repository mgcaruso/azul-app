using Azul.Api.DTOs.Suggestions;

namespace Azul.Api.Services.Suggestions;

public interface IServiceSuggestionService
{
    // POST /api/service-suggestions. userId is null when the person is not signed in.
    Task CreateAsync(Guid? userId, ServiceSuggestionCreateDto dto);

    Task<List<ServiceSuggestionGroupDto>> GetGroupsAsync();
    Task AssignAsync(ServiceSuggestionAssignDto dto);
    Task DismissAsync(ServiceSuggestionDismissDto dto);
}
