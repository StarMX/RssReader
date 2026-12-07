namespace RssReader.Api.Middleware;

/// <summary>
/// Marks a controller action or controller as not requiring authentication.
/// AuthMiddleware respects this attribute instead of hard-coded paths.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
public sealed class AllowAllowAnonymousAttribute : Attribute
{
}
