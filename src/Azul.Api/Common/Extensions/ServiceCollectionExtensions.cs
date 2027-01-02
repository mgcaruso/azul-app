using Azul.Api.Common.Launch;
using Azul.Api.Common.Security;
using Azul.Api.Data;
using Azul.Api.Services;
using Azul.Api.Services.Administrators;
using Azul.Api.Services.Users;
using Azul.Api.Services.Auth;
using Azul.Api.Services.Auth.GooglePhoto;
using Azul.Api.Services.Catalog;
using Azul.Api.Services.Categories;
using Azul.Api.Services.Images;
using Azul.Api.Services.Notifications;
using Azul.Api.Services.Prelaunch;
using Azul.Api.Services.Metrics;
using Azul.Api.Services.Sitemap;
using Azul.Api.Services.Offerings;
using Azul.Api.Services.Providers;
using Azul.Api.Services.Suggestions;
using Azul.Api.Services.Waitlist;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Azul.Api.Common.Extensions;

public static class ServiceCollectionExtensions
{
    // Base de datos, servicios de la app y validadores.
    public static IServiceCollection AddAppServices(
        this IServiceCollection services, IConfiguration configuration)
    {
        var isDevelopment = configuration["ASPNETCORE_ENVIRONMENT"] == "Development";
        services.AddDbContext<AppDbContext>(options =>
        {
            options.UseNpgsql(configuration.GetConnectionString("Default"));
            // Solo en desarrollo: muestra los valores de los parámetros del SQL en el log.
            if (isDevelopment)
            {
                options.EnableSensitiveDataLogging();
            }
        });

        services.AddOptions<LaunchOptions>()
            .Bind(configuration.GetSection("Launch"))
            .Validate(o => o.CategoriesToOpen > 0 && o.ProvidersPerCategory > 0 && o.LatestCount >= 0,
                "Launch:CategoriesToOpen and Launch:ProvidersPerCategory must be greater than 0, Launch:LatestCount 0 or more.")
            .ValidateOnStart();

        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IOfferingService, OfferingService>();
        services.AddScoped<IProviderReadService, ProviderReadService>();
        services.AddScoped<IProviderWriteService, ProviderWriteService>();
        services.AddScoped<IProviderPhotoService, ProviderPhotoService>();
        services.AddScoped<IOfferingSuggestionService, OfferingSuggestionService>();
        services.AddScoped<ICatalogService, CatalogService>();
        services.AddScoped<IWaitlistService, WaitlistService>();
        services.AddScoped<IPrelaunchService, PrelaunchService>();
        services.AddScoped<IMetricsService, MetricsService>();
        services.AddMemoryCache();
        services.AddScoped<ISitemapService, SitemapService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAdministratorService, AdministratorService>();
        services.AddScoped<IAdminUserService, AdminUserService>();
        services.AddSingleton<IPhoneHasher, PhoneHasher>();
        services.AddSingleton<IGoogleTokenValidator, GoogleTokenValidator>();
        services.AddSingleton<PhotoProcessor>();
        services.AddScoped<IGooglePhotoService, GooglePhotoService>();
        // Only Google's picture hosts (checked in GooglePictureUrl), no redirects, and it must not hang the step.
        services.AddHttpClient<IGooglePictureFetcher, GooglePictureFetcher>(client =>
                client.Timeout = TimeSpan.FromSeconds(5))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        AddImageStorage(services, configuration);
        AddWaitlistSubscriber(services, configuration);
        AddProviderNotifier(services, configuration);

        services.AddValidatorsFromAssemblyContaining<Program>();

        return services;
    }

    // With an R2 bucket configured, photos go to Cloudflare R2; without one (development), to wwwroot/photos.
    private static void AddImageStorage(IServiceCollection services, IConfiguration configuration)
    {
        if (string.IsNullOrWhiteSpace(configuration["R2:Bucket"]))
        {
            services.AddSingleton<IImageStorage, LocalImageStorage>();
            return;
        }

        services.Configure<R2Options>(configuration.GetSection("R2"));
        services.AddSingleton<IImageStorage, R2ImageStorage>();
    }

    // With a Brevo key, waitlist emails go to the Brevo list; without one (development), only to the log.
    private static void AddWaitlistSubscriber(IServiceCollection services, IConfiguration configuration)
    {
        if (string.IsNullOrWhiteSpace(configuration["Brevo:ApiKey"]))
        {
            services.AddSingleton<IWaitlistSubscriber, LogWaitlistSubscriber>();
            return;
        }

        services.Configure<BrevoOptions>(configuration.GetSection("Brevo"));
        services.AddHttpClient<IWaitlistSubscriber, BrevoWaitlistSubscriber>(client =>
        {
            client.BaseAddress = new Uri(BrevoWaitlistSubscriber.BaseUrl);
            client.DefaultRequestHeaders.Add("api-key", configuration["Brevo:ApiKey"]);
            client.Timeout = TimeSpan.FromSeconds(10);
        });
    }

    // With a Brevo key, ficha emails go out through Brevo; without one (development), only to the log.
    private static void AddProviderNotifier(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<NotificationOptions>(configuration.GetSection("Notifications"));

        if (string.IsNullOrWhiteSpace(configuration["Brevo:ApiKey"]))
        {
            services.AddSingleton<IProviderNotifier, LogProviderNotifier>();
            return;
        }

        services.AddHttpClient<IProviderNotifier, BrevoProviderNotifier>(client =>
        {
            client.BaseAddress = new Uri(BrevoProviderNotifier.BaseUrl);
            client.DefaultRequestHeaders.Add("api-key", configuration["Brevo:ApiKey"]);
            // The admin waits for this when publishing, so it must not hang.
            client.Timeout = TimeSpan.FromSeconds(10);
        });
    }
}
