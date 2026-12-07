namespace Azul.Api.Common.Exceptions;

// An outside service we depend on (e.g. Brevo) did not answer as expected. Answered as 503: the request can be retried.
public class ServiceUnavailableException(string code, string message) : AppException(code, message);
