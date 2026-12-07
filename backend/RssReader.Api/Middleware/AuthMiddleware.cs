using Microsoft.AspNetCore.Http;
using RssReader.Core.Abstractions;

namespace RssReader.Api.Middleware;

public sealed class AuthMiddleware
{
    private readonly RequestDelegate _next;
    public AuthMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context, IJwtTokenService jwt, IUnitOfWork uow)
    {
        var user = uow.Users.GetSingleUser();
        
        // Check for [AllowAnonymous] on the endpoint
        var allowAnon = context.GetEndpoint()?.Metadata.GetMetadata<RssReader.Api.Middleware.AllowAllowAnonymousAttribute>() != null;
        
        var mustAuth = !allowAnon
                    && context.Request.Path.StartsWithSegments("/api");

        if (mustAuth)
        {
            var auth = context.Request.Headers.Authorization.ToString();
            if (!auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsync("{\"error\":\"missing token\"}");
                return;
            }
            var token = auth.Substring("Bearer ".Length).Trim();
            var userId = jwt.ValidateAndGetUserId(token, out var pv);
            if (userId == null || user == null || user.Id != userId || user.PasswordVersion != pv)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsync("{\"error\":\"invalid token\"}");
                return;
            }
            context.Items["user"] = user;
        }

        await _next(context);
    }
}