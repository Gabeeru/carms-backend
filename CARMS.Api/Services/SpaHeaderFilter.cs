using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CARMS.Api.Services;

/// <summary>
/// CSRF defense-in-depth: every mutating request must carry a custom header
/// that cross-site JavaScript cannot add. Cookies alone (SameSite=Lax) already
/// block most CSRF; this closes the rest.
/// </summary>
public class SpaHeaderFilter : IActionFilter
{
    public const string HeaderName = "X-CARMS-Request";

    public void OnActionExecuting(ActionExecutingContext context)
    {
        var method = context.HttpContext.Request.Method;
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method))
            return;

        if (!context.HttpContext.Request.Headers.ContainsKey(HeaderName))
            context.Result = new ObjectResult(new { error = $"Missing required header: {HeaderName}" })
            {
                StatusCode = StatusCodes.Status400BadRequest
            };
    }

    public void OnActionExecuted(ActionExecutedContext context) { }
}
