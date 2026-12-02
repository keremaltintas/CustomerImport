using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CustomerImport.Application.Dtos;
using CustomerImport.Domain.Enums;

namespace CustomerImport.IntegrationTests.Infrastructure;

public static class Json
{
    /// <summary>API ile aynı JSON ayarları (camelCase, enum'lar metin olarak).</summary>
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
}

public static class HttpClientExtensions
{
    public static string SamplePath(string fileName) => Path.Combine(AppContext.BaseDirectory, "samples", fileName);

    public static async Task<HttpResponseMessage> UploadAsync(this HttpClient client, string fileName, byte[] content, string contentType = "text/csv")
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(file, "file", fileName);
        return await client.PostAsync("/api/imports", form);
    }

    public static async Task<UploadResultDto> UploadSampleAsync(this HttpClient client, string sampleFileName)
    {
        var response = await client.UploadAsync(sampleFileName, await File.ReadAllBytesAsync(SamplePath(sampleFileName)));
        Assert.Equal(System.Net.HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<UploadResultDto>(Json.Options))!;
    }

    public static async Task<T> GetJsonAsync<T>(this HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        if (!response.IsSuccessStatusCode)
            Assert.Fail($"GET {url} → {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>(Json.Options))!;
    }

    /// <summary>Arka planda işlenen aktarım bitene kadar durum uç noktasını yoklar.</summary>
    public static async Task<ImportJobDto> WaitForCompletionAsync(this HttpClient client, Guid importJobId, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromMinutes(2));
        while (true)
        {
            var job = await client.GetJsonAsync<ImportJobDto>($"/api/imports/{importJobId}");
            if (job.Status is not (ImportStatus.Pending or ImportStatus.Processing))
                return job;

            if (DateTime.UtcNow > deadline)
                throw new TimeoutException($"Aktarım {importJobId} süresinde tamamlanmadı. Son durum: {job.Status}");

            await Task.Delay(TimeSpan.FromMilliseconds(250));
        }
    }
}
