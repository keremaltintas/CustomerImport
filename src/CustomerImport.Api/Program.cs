using System.Reflection;
using System.Text.Json.Serialization;
using CustomerImport.Api.ErrorHandling;
using CustomerImport.Application;
using CustomerImport.Application.Options;
using CustomerImport.Infrastructure;
using CustomerImport.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.OpenApi.Models;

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

// --- Swagger (OpenAPI): controller ve DTO'lardaki XML yorumları endpoint açıklaması olarak dokümana eklenir ---
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Müşteri Veri Aktarım API",
        Version = "v1",
        Description =
            "CSV dosyalarındaki müşteri kayıtlarını doğrulayarak merkezi müşteri veritabanına aktaran servis. " +
            "Dosyalar arka planda kuyruk üzerinden işlenir; hatalı ve mükerrer kayıtlar ayrıştırılarak raporlanır."
    });

    // JWT: Swagger'da sağ üstte "Authorize" düğmesi
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "POST /api/auth/login ile aldığınız token değerini yapıştırın (\"Bearer\" yazmadan)."
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
            Array.Empty<string>()
        }
    });

    // Api ve Application projelerinin XML dokümantasyon dosyaları
    foreach (var assembly in new[] { Assembly.GetExecutingAssembly(), typeof(ImportOptions).Assembly })
    {
        var xmlPath = Path.Combine(AppContext.BaseDirectory, $"{assembly.GetName().Name}.xml");
        if (File.Exists(xmlPath))
            options.IncludeXmlComments(xmlPath, includeControllerXmlComments: true);
    }
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
if (!app.Environment.IsDevelopment())
    app.UseHsts();

// Web arayüzü (wwwroot/index.html): giriş, dosya yükleme, canlı takip, hata raporu
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseSwagger();                    // /swagger/v1/swagger.json
app.UseSwaggerUI(options =>          // /swagger  (etkileşimli API dokümanı)
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Müşteri Veri Aktarım API v1");
    options.DocumentTitle = "Müşteri Veri Aktarım API";
});

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

await app.Services.InitializeDatabaseAsync(app.Configuration);
await app.RunAsync();

/// <summary>
/// Integration testlerinin (WebApplicationFactory&lt;Program&gt;) uygulamayı başlatabilmesi için public yapılır.
/// </summary>
public partial class Program { }
