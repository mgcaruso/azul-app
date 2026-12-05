using Azul.Api.DTOs.Suggestions;

namespace Azul.Api.Services.Suggestions;

public interface IOfferingSuggestionService
{
    // POST /api/offering-suggestions. userId is null when the person is not signed in.
    Task CreateAsync(Guid? userId, OfferingSuggestionCreateDto dto);

    Task<List<OfferingSuggestionGroupDto>> GetGroupsAsync();
    Task AssignAsync(OfferingSuggestionAssignDto dto);
    Task DismissAsync(OfferingSuggestionDismissDto dto);
}
