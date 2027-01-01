using System.Text.RegularExpressions;

namespace VaultraMcp.Core.Common.Security;

public sealed record SecretGuardResult(bool IsBlocked, string? RuleName = null, string? Message = null)
{
    public static SecretGuardResult Allowed() => new(false);
    public static SecretGuardResult Blocked(string ruleName, string message) => new(true, ruleName, message);
}

public static partial class SecretGuard
{
    private static readonly (string RuleName, Regex Pattern)[] Rules =
    [
        ("private_key_block", PrivateKeyRegex()),
        ("github_token", GitHubTokenRegex()),
        ("gitlab_token", GitLabTokenRegex()),
        ("openai_anthropic_key", AiProviderKeyRegex()),
        ("stripe_key", StripeKeyRegex()),
        ("slack_token", SlackTokenRegex()),
        ("huggingface_token", HuggingFaceTokenRegex()),
        ("npm_token", NpmTokenRegex()),
        ("aws_access_key", AwsAccessKeyRegex()),
        ("google_api_key", GoogleApiKeyRegex()),
        ("mcp_internal_token", McpInternalTokenRegex()),
        ("inline_credential_assignment", InlineAssignmentRegex()),
        ("bearer_token_header", BearerTokenRegex()),
        ("raw_jwt", RawJwtRegex()),
        ("url_credentials", UrlCredentialsRegex())
    ];

    [GeneratedRegex(@"-----BEGIN [A-Z0-9 ]*PRIVATE KEY-----", RegexOptions.Compiled, 100)]
    private static partial Regex PrivateKeyRegex();

    [GeneratedRegex(@"\b(?:ghp|gho|ghu|ghs)_[A-Za-z0-9]{16,}\b|\bgithub_pat_[A-Za-z0-9_]{20,}\b", RegexOptions.Compiled, 100)]
    private static partial Regex GitHubTokenRegex();

    [GeneratedRegex(@"\bglpat-[A-Za-z0-9_-]{12,}\b", RegexOptions.Compiled, 100)]
    private static partial Regex GitLabTokenRegex();

    [GeneratedRegex(@"\bsk-(?:proj-|ant-)?[A-Za-z0-9_-]{20,}\b", RegexOptions.Compiled, 100)]
    private static partial Regex AiProviderKeyRegex();

    [GeneratedRegex(@"\b(?:sk|rk)_live_[0-9A-Za-z]{16,}\b", RegexOptions.Compiled, 100)]
    private static partial Regex StripeKeyRegex();

    [GeneratedRegex(@"\bxox[baprs]-[0-9A-Za-z-]{10,}\b", RegexOptions.Compiled, 100)]
    private static partial Regex SlackTokenRegex();

    [GeneratedRegex(@"\bhf_[A-Za-z0-9]{20,}\b", RegexOptions.Compiled, 100)]
    private static partial Regex HuggingFaceTokenRegex();

    [GeneratedRegex(@"\bnpm_[A-Za-z0-9]{20,}\b", RegexOptions.Compiled, 100)]
    private static partial Regex NpmTokenRegex();

    [GeneratedRegex(@"\b(?:AKIA|ASIA)[0-9A-Z]{16}\b", RegexOptions.Compiled, 100)]
    private static partial Regex AwsAccessKeyRegex();

    [GeneratedRegex(@"\bAIza[0-9A-Za-z\-_]{35}\b", RegexOptions.Compiled, 100)]
    private static partial Regex GoogleApiKeyRegex();

    [GeneratedRegex(@"\b(?:vlt_(?:live|at|rt|sec|code|sess|poll)|cmm_(?:live|at|rt|sec|code|sess|poll)|haspra_(?:live|at|rt|secret|code|poll)|mur_(?:live|at|rt|sec|code|sess|poll))_[A-Za-z0-9_-]{10,}\b", RegexOptions.Compiled, 100)]
    private static partial Regex McpInternalTokenRegex();

    [GeneratedRegex(@"(?i)\b(?:api_key|apikey|secret_key|access_token|refresh_token|client_secret|qdrant_api_key|gemini_api_key|openai_api_key|owner_passphrase|password|passwd)\s*[:=]\s*['""]?[^\s'""]{8,}", RegexOptions.Compiled, 100)]
    private static partial Regex InlineAssignmentRegex();

    [GeneratedRegex(@"(?i)\bAuthorization\s*:\s*Bearer\s+[A-Za-z0-9._~+/=-]{16,}", RegexOptions.Compiled, 100)]
    private static partial Regex BearerTokenRegex();

    [GeneratedRegex(@"\beyJ[A-Za-z0-9_-]{10,}\.eyJ[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\b", RegexOptions.Compiled, 100)]
    private static partial Regex RawJwtRegex();

    [GeneratedRegex(@"(?i)\bhttps?://[^/\s:@]+:[^/\s@]+@", RegexOptions.Compiled, 100)]
    private static partial Regex UrlCredentialsRegex();

    public static SecretGuardResult Scan(string? content) => Scan(content, customTokenPrefixes: null);

    public static SecretGuardResult Scan(string? content, IEnumerable<string>? customTokenPrefixes)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return SecretGuardResult.Allowed();
        }

        foreach (var (ruleName, pattern) in Rules)
        {
            try
            {
                if (pattern.IsMatch(content))
                {
                    return SecretGuardResult.Blocked(
                        ruleName,
                        $"Secret-Guard rejected content matching sensitive credential rule '{ruleName}'. Remove raw keys/tokens before storing memory.");
                }
            }
            catch (RegexMatchTimeoutException)
            {
                return SecretGuardResult.Blocked(
                    "secret_guard_timeout",
                    "Secret-Guard timed out inspecting content; blocked fail-closed.");
            }
        }

        if (customTokenPrefixes is not null && MatchesCustomTokenPrefix(content, customTokenPrefixes))
        {
            return SecretGuardResult.Blocked(
                "custom_token_prefix",
                "Secret-Guard rejected content matching configured token prefix rule 'custom_token_prefix'. Remove raw keys/tokens before storing memory.");
        }

        return SecretGuardResult.Allowed();
    }

    private static bool MatchesCustomTokenPrefix(string content, IEnumerable<string> customTokenPrefixes)
    {
        const int minSuffixLength = 10;
        foreach (var rawPrefix in customTokenPrefixes)
        {
            var prefix = rawPrefix?.Trim();
            if (string.IsNullOrEmpty(prefix) || prefix.Length < 3)
            {
                continue;
            }

            var searchIndex = 0;
            while (searchIndex <= content.Length - (prefix.Length + minSuffixLength))
            {
                var found = content.IndexOf(prefix, searchIndex, StringComparison.Ordinal);
                if (found < 0)
                {
                    break;
                }

                var hasLeftBoundary = found == 0 || !IsTokenChar(content[found - 1]);
                if (hasLeftBoundary)
                {
                    var suffixStart = found + prefix.Length;
                    var suffixLen = 0;
                    while (suffixStart + suffixLen < content.Length && IsTokenChar(content[suffixStart + suffixLen]))
                    {
                        suffixLen++;
                    }

                    if (suffixLen >= minSuffixLength)
                    {
                        return true;
                    }
                }

                searchIndex = found + 1;
            }
        }

        return false;
    }

    private static bool IsTokenChar(char ch) =>
        char.IsAsciiLetterOrDigit(ch) || ch is '_' or '-';
}
