using Azul.Api.Data;
using Azul.Api.Services.Auth;
using Azul.Api.Services.Auth.GooglePhoto;
using Azul.Api.Services.Images;
using Azul.Api.Services.Notifications;
using Azul.Api.Services.Waitlist;
using Azul.Api.Tests.Images;
using Azul.Api.Tests.Launch;
using Azul.Api.Tests.Notifications;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Azul.Api.Tests.Auth;

// Levanta la API en memoria contra una base de tests propia (azul_tests), que se recrea en cada corrida.
public class AuthApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Por defecto, el Postgres de docker-compose. Se puede cambiar con la variable AZUL_TEST_DB.
    private readonly string connectionString = Environment.GetEnvironmentVariable("AZUL_TEST_DB")
        ?? "Host=localhost;Port=5433;Database=azul_tests;Username=azul;Password=azul_dev";

    // Photos uploaded by the tests (see InMemoryImageStorage).
    public InMemoryImageStorage ImageStorage { get; } = new();

    // Waitlist emails the API sent to the list (Brevo is never called from the tests).
    public FakeWaitlistSubscriber Waitlist { get; } = new();

    // Ficha emails the API sent (Brevo is never called from the tests).
    public FakeProviderNotifier Notifier { get; } = new();

    // Google account pictures (Google is never called from the tests).
    public FakeGooglePictureFetcher GooglePictures { get; } = new();

    public async Task InitializeAsync()
    {
        // Antes de levantar la API, porque al arrancar siembra el catálogo y necesita las tablas.
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options;
        await using var dbContext = new AppDbContext(options);
        await dbContext.Database.EnsureDeletedAsync();
        await dbContext.Database.MigrateAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("Admin:BootstrapEmails:0", "admin@test.com");
        builder.UseSetting("RateLimit:GoogleSignInPerMinute", "1000");
        builder.UseSetting("RateLimit:SignupPerHour", "1000");
        builder.UseSetting("RateLimit:SuggestionPerHour", "1000");
        builder.UseSetting("RateLimit:WaitlistPerHour", "1000");
        builder.UseSetting("RateLimit:PhotoUploadPerHour", "1000");
        builder.UseSetting("RateLimit:GooglePhotoPerHour", "1000");
        // The general per-IP limit (300 a minute) is for real traffic; the whole suite comes from one address.
        builder.UseSetting("RateLimit:PublicPerMinute", "100000");
        // En cada pedido, para que "cerrar sesión en todos lados" se note sin esperar 5 minutos.
        builder.UseSetting("Session:SecurityStampCheckMinutes", "0");
        // Start without the development sample providers, so each test controls which fichas exist.
        builder.UseSetting("DevSeed:Enabled", "false");

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IGoogleTokenValidator, FakeGoogleTokenValidator>();
            services.AddSingleton<IImageStorage>(ImageStorage);
            services.AddSingleton<IWaitlistSubscriber>(Waitlist);
            services.AddSingleton<IProviderNotifier>(Notifier);
            services.AddSingleton<IGooglePictureFetcher>(GooglePictures);
        });
    }

    Task IAsyncLifetime.DisposeAsync() => DisposeAsync().AsTask();
}
