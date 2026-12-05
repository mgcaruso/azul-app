namespace Azul.Api.Common.Exceptions;

public class NotFoundException : AppException
{
    public string Resource { get; }
    public object Id { get; }

    public NotFoundException(string resource, object id)
        : base("not_found", $"No existe {resource} con id {id}.")
    {
        Resource = resource;
        Id = id;
    }

    // For endpoints whose front needs to tell apart which thing was not found.
    public NotFoundException(string code, string resource, object id)
        : base(code, $"The {resource} with id {id} was not found.")
    {
        Resource = resource;
        Id = id;
    }
}
