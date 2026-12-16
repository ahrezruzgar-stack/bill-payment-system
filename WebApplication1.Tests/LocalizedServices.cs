using System.Globalization;
using Microsoft.Extensions.DependencyInjection;

namespace WebApplication1.Tests;

public sealed class LocalizedServices : IDisposable
{
    private readonly ServiceProvider services = new ServiceCollection()
        .AddLogging().AddLocalization().AddTransient<Services.CardValidator>()
        .AddTransient<Services.ReceiptService>().BuildServiceProvider();

    public T Turkish<T>() where T : notnull
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("tr-TR");
        return services.GetRequiredService<T>();
    }

    public void Dispose() => services.Dispose();
}
