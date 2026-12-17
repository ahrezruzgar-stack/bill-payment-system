using Microsoft.AspNetCore.Localization;

namespace WebApplication1;

public sealed class Shared
{
    public static readonly string[] Languages = ["tr-TR", "en-US"];

    public static void Configure(RequestLocalizationOptions options)
    {
        options.SetDefaultCulture(Languages[0])
            .AddSupportedCultures(Languages)
            .AddSupportedUICultures(Languages);
        options.RequestCultureProviders = [new CookieRequestCultureProvider()];
        options.ApplyCurrentCultureToResponseHeaders = true;
    }
}
