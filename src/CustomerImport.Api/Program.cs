using System.Text.Json.Serialization;
using CustomerImport.Api.ErrorHandling;
using CustomerImport.Application;
using CustomerImport.Application.Options;
using CustomerImport.Infrastructure;
using CustomerImport.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.Features;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// --- İstek boyutu sınırları: büyük CSV dosyaları (≈1 milyon satır) için ---
var importOptions = builder.Configuration.GetSection(ImportOptions.SectionName).Get<ImportOptions>() ?? new ImportOptions();
var maxRequestBodySize = importOptions.MaxFileSizeBytes + 10L * 1024 * 1024; // multipart başlıkları için pay

builder.WebHost.ConfigureKestrel(kestrel => kestrel.Limits.MaxRequestBodySize = maxRequestBodySize);
builder.Services.Configure<FormOptions>(form => form.MultipartBodyLengthLimit = maxRequestBodySize);

// --- Katmanlar ---
builder.Services.AddApplication(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);

// --- Web API ---
builder.Services
    .AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// --- OpenAPI: controller'lardaki XML yorumları endpoint açıklaması olarak dokümana eklenir ---
builder.Services.AddOpenApi("v1", options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info ??= new();
        document.Info.Title = "Müşteri Veri Aktarım API";
        document.Info.Version = "v1";
        document.Info.Description =
            "CSV dosyalarındaki müşteri kayıtlarını doğrulayarak merkezi müşteri veritabanına aktaran servis. " +
            "Dosyalar arka planda kuyruk üzerinden işlenir; hatalı ve mükerrer kayıtlar ayrıştırılarak raporlanır.";
        return Task.CompletedTask;
    });
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapOpenApi();                    // /openapi/v1.json
app.MapScalarApiReference(options => // /scalar  (etkileşimli API dokümanı)
{
    options.WithTitle("Müşteri Veri Aktarım API");
});

app.UseHttpsRedirection();
app.MapControllers();
app.MapGet("/", () => Results.Redirect("/scalar")).ExcludeFromDescription();

await app.Services.InitializeDatabaseAsync(app.Configuration);
await app.RunAsync();
