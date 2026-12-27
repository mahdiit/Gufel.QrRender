
using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Providers.License;
using Gufel.QrRender.Providers.Storage;
using System.Text.Json.Serialization;

namespace Gufel.QrRender.Api
{
    public class Program
    {
        public static void Main(string[] args)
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

            // Add services to the container.

            builder.Services.AddSingleton<ILogoRepository, StaticLogoRepository>();
            builder.Services.AddSingleton<ILogoLoader, LogoLoader>();
            builder.Services.AddSingleton<StaticResourceRepository>();
            builder.Services.AddSingleton<IResourceRepository>(sp => sp.GetRequiredService<StaticResourceRepository>());
            builder.Services.AddSingleton<IResourceCatalog>(sp => sp.GetRequiredService<StaticResourceRepository>());

            builder.Services.AddControllers()
                .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

            // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
            builder.Services.AddOpenApi();
            builder.Services.AddSwaggerGen();

            var app = builder.Build();

            // Configure the HTTP request pipeline.

            app.MapOpenApi();

            app.UseSwagger();

            app.UseSwaggerUI();

            app.UseHttpsRedirection();

            app.UseAuthorization();

            app.MapControllers();

            app.Run();
        }
    }
}
