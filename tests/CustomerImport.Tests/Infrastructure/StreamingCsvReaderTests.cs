using System.Text;
using CustomerImport.Application.Abstractions.Csv;
using CustomerImport.Infrastructure.Csv;

namespace CustomerImport.Tests.Infrastructure;

public sealed class StreamingCsvReaderTests
{
    private static async Task<List<CsvRow>> ReadAsync(string content, bool withBom = false)
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        if (withBom) bytes = [.. Encoding.UTF8.GetPreamble(), .. bytes];

        var rows = new List<CsvRow>();
        await foreach (var row in new StreamingCsvReader().ReadAsync(new MemoryStream(bytes), CancellationToken.None))
            rows.Add(row);
        return rows;
    }

    [Fact]
    public async Task Virgulle_ayrilmis_satirlar_okunur_ve_satir_numaralari_dogrudur()
    {
        var rows = await ReadAsync("a,b,c\r\n1,2,3\r\n\r\n4,5,6\r\n");

        Assert.Equal(3, rows.Count);
        Assert.Equal(new[] { "4", "5", "6" }, rows[2].Fields);
        Assert.Equal(4, rows[2].LineNumber); // boş satır atlanır ama numara korunur
    }

    [Fact]
    public async Task Noktali_virgul_ayraci_otomatik_algilanir()
    {
        var rows = await ReadAsync("a;b;c\n1;2,5;3");
        Assert.Equal(new[] { "1", "2,5", "3" }, rows[1].Fields);
    }

    [Fact]
    public async Task Tirnakli_alanlar_ve_kacisli_tirnaklar_desteklenir()
    {
        var rows = await ReadAsync("a,b\n\"Yılmaz, Ayşe\",\"O\"\"Brien\"");
        Assert.Equal(new[] { "Yılmaz, Ayşe", "O\"Brien" }, rows[1].Fields);
    }

    [Fact]
    public async Task Cok_satirli_alan_tek_kayit_olarak_okunur()
    {
        var rows = await ReadAsync("a,b\n\"satir1\nsatir2\",x\n3,4");

        Assert.Equal(3, rows.Count);
        Assert.Equal("satir1\nsatir2", rows[1].Fields[0]);
        Assert.Equal(2, rows[1].LineNumber);
        Assert.Equal(4, rows[2].LineNumber);
    }

    [Fact]
    public async Task Kapanmamis_tirnak_bozuk_satir_olarak_bildirilir()
    {
        var rows = await ReadAsync("a,b\n\"kapanmadi,x");
        Assert.True(rows[^1].IsMalformed);
    }

    [Fact]
    public async Task Utf8_BOM_baslik_alanina_karismaz()
    {
        var rows = await ReadAsync("Customer ID,Ad\n1,Çağrı", withBom: true);
        Assert.Equal("Customer ID", rows[0].Fields[0]);
        Assert.Equal("Çağrı", rows[1].Fields[1]);
    }
}
