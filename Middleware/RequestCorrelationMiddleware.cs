using System.Text.RegularExpressions;

namespace StyleStore.Middleware;

public sealed class RequestCorrelationMiddleware
{
    private const string HeaderName = "X-Request-ID";
    private static readonly Regex ValidId = new("^[a-zA-Z0-9_-]{1,64}$", RegexOptions.Compiled);
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestCorrelationMiddleware> _logger;

    public RequestCorrelationMiddleware(RequestDelegate next, ILogger<RequestCorrelationMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var suppliedId = context.Request.Headers[HeaderName].FirstOrDefault();
        var requestId = !string.IsNullOrWhiteSpace(suppliedId) && ValidId.IsMatch(suppliedId)
            ? suppliedId
            : Guid.NewGuid().ToString("N");

        context.TraceIdentifier = requestId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = requestId;
            return Task.CompletedTask;
        });

        using (_logger.BeginScope(new Dictionary<string, object> { ["RequestId"] = requestId }))
        {
            await _next(context);
        }
    }
}
