using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace VaultraMcp.Core.Infrastructure.Auth;

/// <summary>
/// Applies baseline HTTP security headers across static SPA assets, HTML routes,
/// Admin API, and MCP endpoints without overriding stricter endpoint-specific headers
/// (such as OAuth 2.1 consent nonces and <c>Referrer-Policy: same-origin</c>).
/// </summary>
public sealed class SecurityHeadersMiddleware(
    RequestDelegate next,
    IWebHostEnvironment environment)
{
    private const string ApiCsp = "default-src 'none'; frame-ancestors 'none'";
    private const string BaseDashboardCspPrefix = "default-src 'self'; script-src 'self'";
    private const string BaseDashboardCspSuffix =
        "; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self' data:; connect-src 'self'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    private static readonly Regex InlineScriptRegex = new(
        @"<script\b(?![^>]*\bsrc\s*=)[^>]*>(?<body>[\s\S]*?)</script>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(200));

    private readonly Lock _cacheLock = new();
    private DateTime _cachedIndexWriteUtc = DateTime.MinValue;
    private string _cachedDashboardCsp = BaseDashboardCspPrefix + BaseDashboardCspSuffix;

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        var isApiOrMachinePath = IsApiOrMachinePath(path);
        var dashboardCsp = isApiOrMachinePath ? ApiCsp : ResolveDashboardCsp();

        context.Response.OnStarting(static state =>
        {
            var (httpContext, csp) = ((HttpContext, string))state;
            var headers = httpContext.Response.Headers;

            if (!headers.ContainsKey("X-Content-Type-Options"))
            {
                headers["X-Content-Type-Options"] = "nosniff";
            }

            if (!headers.ContainsKey("X-Frame-Options"))
            {
                headers["X-Frame-Options"] = "DENY";
            }

            if (!headers.ContainsKey("Referrer-Policy"))
            {
                headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            }

            if (!headers.ContainsKey("Cross-Origin-Resource-Policy"))
            {
                headers["Cross-Origin-Resource-Policy"] = "same-origin";
            }

            if (!headers.ContainsKey("Permissions-Policy"))
            {
                headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            }

            if (!headers.ContainsKey("Content-Security-Policy"))
            {
                headers["Content-Security-Policy"] = IsJsonContentType(httpContext.Response.ContentType)
                    ? ApiCsp
                    : csp;
            }

            return Task.CompletedTask;
        }, (context, dashboardCsp));

        await next(context).ConfigureAwait(false);
    }

    internal static bool IsJsonContentType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
        {
            return false;
        }

        return contentType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase) ||
               contentType.StartsWith("application/problem+json", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsApiOrMachinePath(string path)
    {
        return path.StartsWith("/admin/api", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("/mcp", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("/healthz", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("/.well-known", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("/oauth/token", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("/oauth/revoke", StringComparison.OrdinalIgnoreCase);
    }

    internal static IReadOnlyList<string> ExtractInlineScriptHashes(string html)
    {
        if (string.IsNullOrEmpty(html))
        {
            return [];
        }

        var hashes = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            foreach (Match match in InlineScriptRegex.Matches(html))
            {
                var body = match.Groups["body"].Value.Replace("\r\n", "\n", StringComparison.Ordinal);
                if (string.IsNullOrWhiteSpace(body))
                {
                    continue;
                }

                var digest = SHA256.HashData(Encoding.UTF8.GetBytes(body));
                var token = $"'sha256-{Convert.ToBase64String(digest)}'";
                if (seen.Add(token))
                {
                    hashes.Add(token);
                }
            }
        }
        catch (RegexMatchTimeoutException)
        {
            return [];
        }

        return hashes;
    }

    internal static string BuildDashboardCsp(string? indexHtml)
    {
        if (string.IsNullOrEmpty(indexHtml))
        {
            return BaseDashboardCspPrefix + BaseDashboardCspSuffix;
        }

        var hashes = ExtractInlineScriptHashes(indexHtml);
        if (hashes.Count == 0)
        {
            return BaseDashboardCspPrefix + BaseDashboardCspSuffix;
        }

        return $"{BaseDashboardCspPrefix} {string.Join(' ', hashes)}{BaseDashboardCspSuffix}";
    }

    private string ResolveDashboardCsp()
    {
        var webRoot = environment.WebRootPath;
        if (string.IsNullOrWhiteSpace(webRoot))
        {
            return BaseDashboardCspPrefix + BaseDashboardCspSuffix;
        }

        var indexPath = Path.Combine(webRoot, "index.html");
        try
        {
            if (!File.Exists(indexPath))
            {
                return BaseDashboardCspPrefix + BaseDashboardCspSuffix;
            }

            var writeUtc = File.GetLastWriteTimeUtc(indexPath);
            lock (_cacheLock)
            {
                if (writeUtc == _cachedIndexWriteUtc)
                {
                    return _cachedDashboardCsp;
                }

                var html = File.ReadAllText(indexPath, Encoding.UTF8);
                _cachedDashboardCsp = BuildDashboardCsp(html);
                _cachedIndexWriteUtc = writeUtc;
                return _cachedDashboardCsp;
            }
        }
        catch (IOException)
        {
            return BaseDashboardCspPrefix + BaseDashboardCspSuffix;
        }
        catch (UnauthorizedAccessException)
        {
            return BaseDashboardCspPrefix + BaseDashboardCspSuffix;
        }
    }
}
