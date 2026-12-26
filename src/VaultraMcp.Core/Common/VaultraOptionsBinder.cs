using Microsoft.Extensions.Configuration;

namespace VaultraMcp.Core.Common;

/// <summary>
/// Binds <see cref="VaultraOptions"/> from <see cref="IConfiguration"/> with replace semantics for list
/// properties instead of .NET <c>ConfigurationBinder</c>'s default list-append behavior, while preserving
/// non-empty default initializers when keys are omitted or <c>null</c> and preventing lower-precedence
/// providers (such as <c>appsettings.json</c>) from leaking trailing array indices into shorter overrides.
/// </summary>
public static class VaultraOptionsBinder
{
    public static VaultraOptions Bind(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var options = new VaultraOptions();
        Bind(configuration, options);
        return options;
    }

    public static void Bind(IConfiguration configuration, VaultraOptions target)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(target);

        var section = configuration.GetSection(VaultraOptions.SectionName);

        target.Storage ??= new StorageOptions();
        target.Auth ??= new AuthOptions();

        // Snapshot previous/default lists and detach them from target before section.Bind(target)
        // so ConfigurationBinder can never mutate snapshots or append onto defaults.
        var prevAllowedCategories = target.Storage.AllowedCategories;
        var prevAcceptedPatPrefixes = target.Auth.AcceptedPatPrefixes;
        var prevAllowedRedirectUriPatterns = target.Auth.AllowedRedirectUriPatterns;

        target.Storage.AllowedCategories = [];
        target.Auth.AcceptedPatPrefixes = [];
        target.Auth.AllowedRedirectUriPatterns = [];

        section.Bind(target);

        target.Storage ??= new StorageOptions();
        target.Auth ??= new AuthOptions();

        target.Storage.AllowedCategories = BindStringListOrKeep(
            configuration,
            section.GetSection(nameof(VaultraOptions.Storage)).GetSection(nameof(StorageOptions.AllowedCategories)),
            prevAllowedCategories,
            StringComparer.OrdinalIgnoreCase);

        target.Auth.AcceptedPatPrefixes = BindStringListOrKeep(
            configuration,
            section.GetSection(nameof(VaultraOptions.Auth)).GetSection(nameof(AuthOptions.AcceptedPatPrefixes)),
            prevAcceptedPatPrefixes,
            StringComparer.Ordinal);

        target.Auth.AllowedRedirectUriPatterns = BindStringListOrKeep(
            configuration,
            section.GetSection(nameof(VaultraOptions.Auth)).GetSection(nameof(AuthOptions.AllowedRedirectUriPatterns)),
            prevAllowedRedirectUriPatterns,
            StringComparer.Ordinal);
    }

    private static List<string> BindStringListOrKeep(
        IConfiguration rootConfiguration,
        IConfigurationSection listSection,
        List<string>? previous,
        StringComparer comparer)
    {
        if (rootConfiguration is IConfigurationRoot configRoot)
        {
            var providers = configRoot.Providers.ToList();
            for (var i = providers.Count - 1; i >= 0; i--)
            {
                var provider = providers[i];
                var childKeys = provider
                    .GetChildKeys([], listSection.Path)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (childKeys.Count > 0)
                {
                    childKeys.Sort(CompareConfigKeys);
                    var values = new List<string>(childKeys.Count);
                    foreach (var childKey in childKeys)
                    {
                        var fullKey = ConfigurationPath.Combine(listSection.Path, childKey);
                        if (provider.TryGet(fullKey, out var value) && value is not null)
                        {
                            values.Add(value);
                        }
                    }

                    return NormalizeDistinctStrings(values, comparer);
                }

                // JsonConfigurationFileParser emits exact empty string "" for explicit empty JSON arrays [].
                // Omitted keys and JSON null (Value == null) fall through to lower-precedence providers / defaults.
                if (provider.TryGet(listSection.Path, out var exactValue) && exactValue is "")
                {
                    return [];
                }
            }

            return previous is null ? [] : NormalizeDistinctStrings(previous, comparer);
        }

        var children = listSection.GetChildren().ToList();
        if (children.Count > 0)
        {
            return NormalizeDistinctStrings(children.Select(c => c.Value ?? string.Empty), comparer);
        }

        if (listSection.Value is "")
        {
            return [];
        }

        return previous is null ? [] : NormalizeDistinctStrings(previous, comparer);
    }

    private static int CompareConfigKeys(string left, string right)
    {
        var leftIsInt = int.TryParse(left, out var leftNum);
        var rightIsInt = int.TryParse(right, out var rightNum);
        if (leftIsInt && rightIsInt)
        {
            return leftNum.CompareTo(rightNum);
        }

        return string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
    }

    private static List<string> NormalizeDistinctStrings(IEnumerable<string> values, StringComparer comparer)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(comparer);

        foreach (var raw in values)
        {
            var trimmed = raw?.Trim();
            if (!string.IsNullOrWhiteSpace(trimmed) && seen.Add(trimmed))
            {
                result.Add(trimmed);
            }
        }

        return result;
    }
}
