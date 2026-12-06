using Azul.Api.Common.Exceptions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace Azul.Api.Common.Launch;

// Marks an endpoint that shows fichas to the public. During the prelaunch it answers 404 with the code
// not_available_yet before the action runs, so nobody can browse the guide by calling the API directly.
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public class HiddenDuringPrelaunchAttribute : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var launch = context.HttpContext.RequestServices.GetRequiredService<IOptions<LaunchOptions>>().Value;
        if (launch.IsPrelaunch)
        {
            throw new NotAvailableYetException();
        }
    }
}
