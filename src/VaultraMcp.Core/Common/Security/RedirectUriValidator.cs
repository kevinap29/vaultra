namespace VaultraMcp.Core.Common.Security;

public static class RedirectUriValidator
{
    public static bool IsAllowed(string? redirectUri, IReadOnlyCollection<string> allowedPatterns, out Uri? parsedUri)
    {
        parsedUri = null;
        if (string.IsNullOrWhiteSpace(redirectUri))
        {
            return false;
        }

        var trimmed = redirectUri.Trim();
        if (trimmed.Contains('#', StringComparison.Ordinal) ||
            trimmed.Contains('\\', StringComparison.Ordinal) ||
            ContainsControlCharacter(trimmed))
        {
            return false;
        }

        if (AuthorityContainsUserInfoDelimiter(trimmed))
        {
            return false;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (!string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Fragment))
        {
            return false;
        }

        if (uri.Port is < 1 or > 65535 || string.IsNullOrEmpty(uri.Host))
        {
            return false;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
            !IsLoopbackHttp(uri))
        {
            return false;
        }

        foreach (var pattern in allowedPatterns)
        {
            if (string.IsNullOrWhiteSpace(pattern))
            {
                continue;
            }

            if (TryParsePattern(pattern.Trim(), out var parsedPattern) && MatchesPattern(uri, parsedPattern))
            {
                parsedUri = uri;
                return true;
            }
        }

        return false;
    }

    private readonly record struct ParsedPattern(
        string Scheme,
        string HostPattern,
        bool IsWildcardSubdomain,
        int? ExactPort,
        bool AllowAnyPort,
        string PathPattern);

    private static bool IsLoopbackHttp(Uri uri)
    {
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return string.Equals(uri.Host, "127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(uri.Host, "[::1]", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(uri.Host, "::1", StringComparison.OrdinalIgnoreCase);
    }

    private static bool ContainsControlCharacter(string value)
    {
        foreach (var ch in value)
        {
            if (char.IsControl(ch))
            {
                return true;
            }
        }

        return false;
    }

    private static bool AuthorityContainsUserInfoDelimiter(string candidate)
    {
        var schemeSep = candidate.IndexOf("://", StringComparison.Ordinal);
        if (schemeSep < 0)
        {
            return true;
        }

        var authorityStart = schemeSep + 3;
        var authorityEnd = candidate.IndexOfAny(['/', '?', '#'], authorityStart);
        var authority = authorityEnd >= 0
            ? candidate.AsSpan(authorityStart, authorityEnd - authorityStart)
            : candidate.AsSpan(authorityStart);

        return authority.Contains('@');
    }

    private static bool TryParsePattern(string pattern, out ParsedPattern parsed)
    {
        parsed = default;
        if (pattern.Contains('#', StringComparison.Ordinal) ||
            pattern.Contains('\\', StringComparison.Ordinal) ||
            ContainsControlCharacter(pattern))
        {
            return false;
        }

        var schemeSep = pattern.IndexOf("://", StringComparison.Ordinal);
        if (schemeSep <= 0)
        {
            return false;
        }

        var scheme = pattern[..schemeSep];
        if (!string.Equals(scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var rest = pattern[(schemeSep + 3)..];
        var pathStart = rest.IndexOf('/');
        var queryStart = rest.IndexOf('?');
        if (queryStart >= 0 && (pathStart < 0 || queryStart < pathStart))
        {
            return false;
        }

        var authority = pathStart >= 0 ? rest[..pathStart] : rest;
        var pathPattern = pathStart >= 0 ? rest[pathStart..] : "/";
        if (string.IsNullOrEmpty(authority) ||
            authority.Contains('@', StringComparison.Ordinal) ||
            pathPattern.Contains('?', StringComparison.Ordinal))
        {
            return false;
        }

        string hostPattern;
        string? portSpec;
        if (authority.StartsWith('['))
        {
            var closeBracket = authority.IndexOf(']');
            if (closeBracket <= 1)
            {
                return false;
            }

            hostPattern = authority[..(closeBracket + 1)];
            var afterBracket = authority[(closeBracket + 1)..];
            if (afterBracket.Length == 0)
            {
                portSpec = null;
            }
            else if (afterBracket[0] == ':')
            {
                portSpec = afterBracket[1..];
            }
            else
            {
                return false;
            }
        }
        else
        {
            var firstColon = authority.IndexOf(':');
            if (firstColon >= 0)
            {
                if (authority.IndexOf(':', firstColon + 1) >= 0)
                {
                    return false;
                }

                hostPattern = authority[..firstColon];
                portSpec = authority[(firstColon + 1)..];
            }
            else
            {
                hostPattern = authority;
                portSpec = null;
            }
        }

        if (string.IsNullOrEmpty(hostPattern))
        {
            return false;
        }

        var isWildcardSubdomain = false;
        if (hostPattern.StartsWith("*.", StringComparison.Ordinal))
        {
            var suffix = hostPattern[1..];
            if (suffix.Contains('*', StringComparison.Ordinal) ||
                suffix.Length < 4 ||
                suffix.IndexOf('.', 1) < 0 ||
                !IsValidDomainName(suffix[1..]))
            {
                return false;
            }

            isWildcardSubdomain = true;
            hostPattern = suffix;
        }
        else if (hostPattern.Contains('*', StringComparison.Ordinal))
        {
            return false;
        }

        int? exactPort = null;
        var allowAnyPort = false;
        if (portSpec is not null)
        {
            if (string.Equals(portSpec, "*", StringComparison.Ordinal))
            {
                allowAnyPort = true;
            }
            else if (int.TryParse(portSpec, out var parsedPort) && parsedPort is >= 1 and <= 65535)
            {
                exactPort = parsedPort;
            }
            else
            {
                return false;
            }
        }

        var firstWildcard = pathPattern.IndexOf('*');
        if (firstWildcard >= 0 && firstWildcard != pathPattern.Length - 1)
        {
            return false;
        }

        parsed = new ParsedPattern(scheme, hostPattern, isWildcardSubdomain, exactPort, allowAnyPort, pathPattern);
        return true;
    }

    private static bool MatchesPattern(Uri uri, ParsedPattern pattern)
    {
        if (!string.Equals(uri.Scheme, pattern.Scheme, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (pattern.AllowAnyPort)
        {
            if (uri.Port is < 1 or > 65535)
            {
                return false;
            }
        }
        else if (pattern.ExactPort.HasValue)
        {
            if (uri.Port != pattern.ExactPort.Value)
            {
                return false;
            }
        }
        else
        {
            var defaultPort = string.Equals(pattern.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
                ? 443
                : 80;
            if (uri.Port != defaultPort)
            {
                return false;
            }
        }

        if (pattern.IsWildcardSubdomain)
        {
            if (uri.HostNameType != UriHostNameType.Dns)
            {
                return false;
            }

            if (uri.Host.Length <= pattern.HostPattern.Length ||
                !uri.Host.EndsWith(pattern.HostPattern, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var subdomain = uri.Host[..^pattern.HostPattern.Length];
            if (!IsValidDomainName(subdomain))
            {
                return false;
            }
        }
        else if (!string.Equals(uri.Host, pattern.HostPattern, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return MatchesPath(uri.AbsolutePath, pattern.PathPattern);
    }

    private static bool MatchesPath(string actualPath, string pathPattern)
    {
        if (!pathPattern.EndsWith('*'))
        {
            return string.Equals(actualPath, pathPattern, StringComparison.Ordinal);
        }

        var prefix = pathPattern[..^1];
        return actualPath.StartsWith(prefix, StringComparison.Ordinal);
    }

    private static bool IsValidDomainName(string host)
    {
        if (string.IsNullOrEmpty(host) || host.Length > 253 || host.StartsWith('.') || host.EndsWith('.'))
        {
            return false;
        }

        var labels = host.Split('.');
        foreach (var label in labels)
        {
            if (label.Length is < 1 or > 63 || label[0] == '-' || label[^1] == '-')
            {
                return false;
            }

            foreach (var ch in label)
            {
                if (!char.IsAsciiLetterOrDigit(ch) && ch != '-')
                {
                    return false;
                }
            }
        }

        return true;
    }
}
