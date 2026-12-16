namespace Hydrator.Clients.Tcgdex;

/// <summary>
/// Configuration for <see cref="ITcgdexClient"/>. TCGdex is free and requires
/// no API key, so unlike other clients in this library there's nothing here
/// that must come from Key Vault — both settings have sane defaults and are
/// only worth overriding (via <see cref="BaseUrlConfigurationKey"/> /
/// <see cref="DefaultLanguageConfigurationKey"/>) for testing or to change
/// the default response language.
/// </summary>
public sealed class TcgdexOptions
{
    /// <summary>App setting / environment variable name an optional base URL override is read from.</summary>
    public const string BaseUrlConfigurationKey = "TCGMARKETPLACE_TCGDEX_BASE_URL";

    /// <summary>App setting / environment variable name an optional default language override is read from.</summary>
    public const string DefaultLanguageConfigurationKey = "TCGMARKETPLACE_TCGDEX_DEFAULT_LANGUAGE";

    /// <summary>Must end with a trailing slash — every request is resolved as a relative URI against this.</summary>
    public string BaseUrl { get; set; } = "https://api.tcgdex.net/v2/";

    /// <summary>Language segment used when a call doesn't specify one, e.g. <c>"en"</c>.</summary>
    public string DefaultLanguage { get; set; } = "en";
}
