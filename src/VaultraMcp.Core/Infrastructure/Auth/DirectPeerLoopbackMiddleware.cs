using System.Net;
using Microsoft.AspNetCore.Http;
using VaultraMcp.Core.Common;

namespace VaultraMcp.Core.Infrastructure.Auth;

/// <summary>
/// Captures whether the direct TCP peer is loopback BEFORE UseForwardedHeaders mutates RemoteIpAddress.
/// </summary>
public sealed class DirectPeerLoopbackMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        var remoteIp = context.Connection.RemoteIpAddress;
        var isLoopback = remoteIp is null || IPAddress.IsLoopback(remoteIp);
        context.Items[VaultraConstants.DirectPeerIsLoopbackItemKey] = isLoopback;
        if (remoteIp is not null)
        {
            context.Items[VaultraConstants.DirectPeerRemoteIpItemKey] = remoteIp;
        }

        return next(context);
    }
}

public static class HttpRequestContextHelper
{
    private const int MaxIpHeaderLength = 64;

    public static bool DirectPeerIsLoopback(HttpContext context)
    {
        if (context.Items.TryGetValue(VaultraConstants.DirectPeerIsLoopbackItemKey, out var value) &&
            value is bool flag)
        {
            return flag;
        }

        var remoteIp = context.Connection.RemoteIpAddress;
        return remoteIp is null || IPAddress.IsLoopback(remoteIp);
    }

    public static string ResolveClientIp(HttpContext context, VaultraOptions options) =>
        ResolveClientIp(context, options.TrustProxyHeaders, options.TrustCloudflareHeaders);

    public static string ResolveClientIp(
        HttpContext context,
        bool trustProxyHeaders,
        bool trustCloudflareHeaders = false)
    {
        if (!trustProxyHeaders || !DirectPeerIsLoopback(context))
        {
            var directPeerIp = TryGetDirectPeerRemoteIp(context) ?? context.Connection.RemoteIpAddress;
            return NormalizeIpAddress(directPeerIp);
        }

        if (trustCloudflareHeaders &&
            context.Request.Headers.TryGetValue("CF-Connecting-IP", out var cfValues) &&
            cfValues.Count == 1)
        {
            var candidate = cfValues[0]?.Trim();
            if (!string.IsNullOrEmpty(candidate) &&
                candidate.Length <= MaxIpHeaderLength &&
                IPAddress.TryParse(candidate, out var parsedCfIp))
            {
                return NormalizeIpAddress(parsedCfIp);
            }
        }

        return NormalizeIpAddress(context.Connection.RemoteIpAddress);
    }

    private static IPAddress? TryGetDirectPeerRemoteIp(HttpContext context) =>
        context.Items.TryGetValue(VaultraConstants.DirectPeerRemoteIpItemKey, out var value) &&
        value is IPAddress ip
            ? ip
            : null;

    private static string NormalizeIpAddress(IPAddress? ip)
    {
        if (ip is null)
        {
            return "127.0.0.1";
        }

        return (ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip).ToString();
    }

    public static bool IsSecureRequest(HttpContext context, bool trustProxyHeaders)
    {
        if (context.Request.IsHttps)
        {
            return true;
        }

        if (trustProxyHeaders && DirectPeerIsLoopback(context))
        {
            var proto = context.Request.Headers["X-Forwarded-Proto"].FirstOrDefault();
            return string.Equals(proto?.Trim(), "https", StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    public static bool IsSameOriginRequest(HttpContext context, VaultraOptions options)
    {
        if (context.Request.Headers.TryGetValue("Sec-Fetch-Site", out var fetchSiteValues) && fetchSiteValues.Count > 0)
        {
            foreach (var rawFetchSite in fetchSiteValues)
            {
                var fetchSite = rawFetchSite?.Trim();
                if (!string.Equals(fetchSite, "same-origin", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(fetchSite, "none", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
        }

        var allowedOrigins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var publicOrigin = TryNormalizeOrigin(options.GetNormalizedPublicOrigin());
        if (publicOrigin is not null)
        {
            allowedOrigins.Add(publicOrigin);
        }

        if (context.Request.Host.HasValue)
        {
            var scheme = IsSecureRequest(context, options.TrustProxyHeaders)
                ? Uri.UriSchemeHttps
                : context.Request.Scheme;
            var requestOrigin = TryNormalizeOrigin($"{scheme}://{context.Request.Host.Value}");
            if (requestOrigin is not null)
            {
                allowedOrigins.Add(requestOrigin);
            }
        }

        if (context.Request.Headers.TryGetValue("Origin", out var originValues) && originValues.Count > 0)
        {
            foreach (var rawOrigin in originValues)
            {
                var normalized = TryNormalizeOrigin(rawOrigin?.Trim());
                if (normalized is null || !allowedOrigins.Contains(normalized))
                {
                    return false;
                }
            }
        }

        if (context.Request.Headers.TryGetValue("Referer", out var refererValues) && refererValues.Count > 0)
        {
            foreach (var rawReferer in refererValues)
            {
                var normalized = TryNormalizeOrigin(rawReferer?.Trim());
                if (normalized is null || !allowedOrigins.Contains(normalized))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static string? TryNormalizeOrigin(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            string.Equals(value, "null", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            return null;
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            return null;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return uri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
    }
}
