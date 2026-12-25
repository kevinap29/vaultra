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
        ("aws_access_key", AwsAccessKeyRegex()),
        ("google_api_key", GoogleApiKeyRegex()),
        ("mcp_internal_token", McpInternalTokenRegex()),
        ("inline_credential_assignment", InlineAssignmentRegex()),
        ("bearer_token_header", BearerTokenRegex())
    ];

    [GeneratedRegex(@"-----BEGIN [A-Z0-9 ]*PRIVATE KEY-----", RegexOptions.Compiled, 100)]
    private static partial Regex PrivateKeyRegex();

    [GeneratedRegex(@"\b(?:ghp|gho|ghu|ghs)_[A-Za-z0-9]{16,}\b|\bgithub_pat_[A-Za-z0-9_]{20,}\b", RegexOptions.Compiled, 100)]
    private static partial Regex GitHubTokenRegex();

    [GeneratedRegex(@"\bglpat-[A-Za-z0-9_-]{12,}\b", RegexOptions.Compiled, 100)]
    private static partial Regex GitLabTokenRegex();

    [GeneratedRegex(@"\bsk-(?:proj-|ant-)?[A-Za-z0-9_-]{20,}\b", RegexOptions.Compiled, 100)]
    private static partial Regex AiProviderKeyRegex();

    [GeneratedRegex(@"\b(?:AKIA|ASIA)[0-9A-Z]{16}\b", RegexOptions.Compiled, 100)]
    private static partial Regex AwsAccessKeyRegex();

    [GeneratedRegex(@"\bAIza[0-9A-Za-z\-_]{35}\b", RegexOptions.Compiled, 100)]
    private static partial Regex GoogleApiKeyRegex();

    [GeneratedRegex(@"\b(?:vlt_(?:live|at|rt|sec|code|sess|poll)|cmm_(?:live|at|rt|sec|code|sess|poll)|haspra_(?:live|at|rt|secret|code|poll))_[A-Za-z0-9_-]{10,}\b", RegexOptions.Compiled, 100)]
    private static partial Regex McpInternalTokenRegex();

    [GeneratedRegex(@"(?i)\b(?:api_key|apikey|secret_key|access_token|refresh_token|client_secret|qdrant_api_key|gemini_api_key|openai_api_key|owner_passphrase|password|passwd)\s*[:=]\s*['""]?[^\s'""]{8,}", RegexOptions.Compiled, 100)]
    private static partial Regex InlineAssignmentRegex();

    [GeneratedRegex(@"(?i)\bAuthorization\s*:\s*Bearer\s+[A-Za-z0-9._~+/=-]{16,}", RegexOptions.Compiled, 100)]
    private static partial Regex BearerTokenRegex();

    public static SecretGuardResult Scan(string? content)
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

        return SecretGuardResult.Allowed();
    }
}
