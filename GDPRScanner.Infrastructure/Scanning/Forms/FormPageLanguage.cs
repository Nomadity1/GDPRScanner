namespace GDPRScanner.Infrastructure.Scanning.Forms;

internal enum FormPageLanguage
{
    Unspecified,
    Swedish,
    English
}

// Language preference belongs to the scanned pages, independently of the report's UI language.
internal static class FormPageLanguages
{
    internal static FormPageLanguage FromHint(string? hint)
    {
        var language = hint?.Trim().Replace('_', '-').Split('-')[0].ToLowerInvariant();
        return language switch
        {
            "sv" or "svenska" => FormPageLanguage.Swedish,
            "en" or "english" => FormPageLanguage.English,
            _ => FormPageLanguage.Unspecified
        };
    }

    internal static FormPageLanguage FromUrl(Uri uri)
    {
        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            var name = Uri.UnescapeDataString(parts[0]).ToLowerInvariant();
            if (parts.Length != 2 || name is not ("lang" or "language" or "locale" or "culture")) continue;
            var result = FromHint(Uri.UnescapeDataString(parts[1]));
            if (result != FormPageLanguage.Unspecified) return result;
        }
        var firstSegment = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (firstSegment is null) return FormPageLanguage.Unspecified;
        var segment = Uri.UnescapeDataString(firstSegment).Replace('_', '-');
        var cultureParts = segment.Split('-');
        if (cultureParts.Length > 1 && (cultureParts.Length != 2
            || !((cultureParts[1].Length == 2 && cultureParts[1].All(char.IsAsciiLetter))
                || (cultureParts[1].Length == 3 && cultureParts[1].All(char.IsAsciiDigit)))))
            return FormPageLanguage.Unspecified;
        // Some sites use the country code /se/ for their Swedish version.
        return segment.Equals("se", StringComparison.OrdinalIgnoreCase)
            ? FormPageLanguage.Swedish : FromHint(segment);
    }

    internal static FormPageLanguage Resolve(Uri uri, string? hint, FormPageLanguage inherited)
    {
        var explicitLanguage = FromUrl(uri);
        if (explicitLanguage != FormPageLanguage.Unspecified) return explicitLanguage;
        var declaredLanguage = FromHint(hint);
        return declaredLanguage != FormPageLanguage.Unspecified ? declaredLanguage : inherited;
    }
}
