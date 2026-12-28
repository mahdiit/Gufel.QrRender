using Gufel.QrRender.Api.Features.Assets;
using Gufel.QrRender.Api.Features.Assets.CreateAsset;
using Gufel.QrRender.Api.Features.Assets.DeleteAsset;
using Gufel.QrRender.Api.Features.Assets.GetAsset;
using Gufel.QrRender.Api.Features.Assets.ListAssets;
using Gufel.QrRender.Api.Features.Assets.ReplaceAsset;
using Gufel.QrRender.Api.Features.Assets.Validation;
using Gufel.QrRender.Api.Features.Rendering;
using Gufel.QrRender.Api.Features.Rendering.GetByOption;
using Gufel.QrRender.Api.Features.Rendering.GetByTemplateId;
using Gufel.QrRender.Api.Features.Templates;
using Gufel.QrRender.Api.Features.Templates.CreateTemplate;
using Gufel.QrRender.Api.Features.Templates.DeleteTemplate;
using Gufel.QrRender.Api.Features.Templates.GetTemplate;
using Gufel.QrRender.Api.Features.Templates.ListTemplates;
using Gufel.QrRender.Api.Features.Templates.ReplaceTemplate;
using Gufel.QrRender.Api.Features.Templates.Validation;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Providers.License;
using Gufel.QrRender.Providers.Storage;
using System.Text.Json.Serialization;

namespace Gufel.QrRender.Api
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            var licenseTypeValue = builder.Configuration["LICENSE_TYPE"] ?? builder.Configuration["LicenseType"];
            var licenseType = LicenseType.OpenSource;
            if (!string.IsNullOrWhiteSpace(licenseTypeValue) &&
                (!Enum.TryParse(licenseTypeValue, ignoreCase: true, out licenseType) || !Enum.IsDefined(licenseType)))
            {
                throw new InvalidOperationException(
                    $"Invalid LICENSE_TYPE value '{licenseTypeValue}'. Supported values: {string.Join(", ", Enum.GetNames<LicenseType>())}.");
            }

            var licenseKey = builder.Configuration["LICENSE_KEY"]
                ?? builder.Configuration["LICENSE"]
                ?? builder.Configuration["License"];

            LicenseManager.SetLicense(licenseType, licenseKey);

            builder.WebHost.ConfigureKestrel(options =>
                options.Limits.MaxRequestBodySize = AssetRequestLimits.MaxRequestBytes);

            builder.Services.AddCatalogStorage(builder.Configuration);
            builder.Services.AddSingleton<IRasterLogoLoader, MagickRasterLogoLoader>();

            builder.Services.AddSingleton<LogoContentValidator>();
            builder.Services.AddScoped<AssetWriteValidator>();
            builder.Services.AddScoped<TemplateWriteValidator>();

            builder.Services.AddScoped<ListAssetsHandler>();
            builder.Services.AddScoped<GetAssetHandler>();
            builder.Services.AddScoped<CreateAssetHandler>();
            builder.Services.AddScoped<ReplaceAssetHandler>();
            builder.Services.AddScoped<DeleteAssetHandler>();

            builder.Services.AddScoped<ListTemplatesHandler>();
            builder.Services.AddScoped<GetTemplateHandler>();
            builder.Services.AddScoped<CreateTemplateHandler>();
            builder.Services.AddScoped<ReplaceTemplateHandler>();
            builder.Services.AddScoped<DeleteTemplateHandler>();

            builder.Services.AddScoped<QrExportService>();
            builder.Services.AddScoped<GetByTemplateIdHandler>();
            builder.Services.AddScoped<GetByOptionHandler>();

            builder.Services.AddControllers()
                .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

            builder.Services.AddOpenApi();
            builder.Services.AddSwaggerGen();

            var app = builder.Build();

            await InitializeCatalogAsync(app.Services);

            app.Use(async (context, next) =>
            {
                if (context.Request.Path.StartsWithSegments("/api/assets")
                    && context.Request.ContentLength is > AssetRequestLimits.MaxRequestBytes)
                {
                    context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                    return;
                }

                await next(context);
            });

            app.MapOpenApi();

            app.UseSwagger();

            app.UseSwaggerUI();

            app.UseHttpsRedirection();

            app.UseAuthorization();

            app.MapControllers();

            await app.RunAsync();
        }

        public static async Task InitializeCatalogAsync(IServiceProvider services)
        {
            var settings = services.GetRequiredService<StorageSettings>();
            try
            {
                await using var scope = services.CreateAsyncScope();
                var initializer = scope.ServiceProvider.GetRequiredService<CatalogInitializer>();
                await initializer.InitializeAsync();
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(StorageDiagnostics.DescribeStartupFailure(settings, ex));
            }
        }
    }
}
