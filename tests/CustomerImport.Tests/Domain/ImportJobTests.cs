using CustomerImport.Domain.Common;
using CustomerImport.Domain.Entities;
using CustomerImport.Domain.Enums;

namespace CustomerImport.Tests.Domain;

public sealed class ImportJobTests
{
    private static readonly DateTime Now = new(2026, 11, 29, 10, 0, 0, DateTimeKind.Utc);

    private static ImportJob StartedJob()
    {
        var job = ImportJob.Create("musteriler.csv", "/tmp/a.csv", 100, Now);
        job.Start(Now);
        return job;
    }

    [Fact]
    public void Yeni_is_Pending_durumunda_ve_islem_numarali_olusur()
    {
        var job = ImportJob.Create("musteriler.csv", "/tmp/a.csv", 100, Now);

        Assert.Equal(ImportStatus.Pending, job.Status);
        Assert.StartsWith("IMP-20261129-100000-", job.TransactionNumber);
        Assert.NotEqual(Guid.Empty, job.Id);
    }

    [Fact]
    public void Islem_numaralari_benzersizdir()
    {
        var numbers = Enumerable.Range(0, 1000)
            .Select(_ => ImportJob.Create("a.csv", "/tmp/a.csv", 1, Now).TransactionNumber)
            .ToHashSet();
        Assert.Equal(1000, numbers.Count);
    }

    [Fact]
    public void Tum_kayitlar_basariliysa_Completed_olur()
    {
        var job = StartedJob();
        job.UpdateProgress(10, 10, 0, 0);
        job.Complete(Now);
        Assert.Equal(ImportStatus.Completed, job.Status);
        Assert.Equal(10, job.ProcessedRecords);
    }

    [Theory]
    [InlineData(10, 7, 2, 1)]
    [InlineData(10, 9, 0, 1)]
    [InlineData(10, 9, 1, 0)]
    public void Kismen_basariliysa_PartiallyCompleted_olur(long total, long ok, long failed, long dup)
    {
        var job = StartedJob();
        job.UpdateProgress(total, ok, failed, dup);
        job.Complete(Now);
        Assert.Equal(ImportStatus.PartiallyCompleted, job.Status);
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(10, 0, 5, 5)]
    public void Hic_kayit_aktarilmadiysa_Failed_olur(long total, long ok, long failed, long dup)
    {
        var job = StartedJob();
        job.UpdateProgress(total, ok, failed, dup);
        job.Complete(Now);
        Assert.Equal(ImportStatus.Failed, job.Status);
        Assert.NotNull(job.FailureReason);
    }

    [Fact]
    public void Pending_olmayan_is_tekrar_baslatilamaz()
    {
        var job = StartedJob();
        Assert.Throws<DomainException>(() => job.Start(Now));
    }

    [Fact]
    public void Biten_is_tekrar_Failed_yapilamaz()
    {
        var job = StartedJob();
        job.UpdateProgress(1, 1, 0, 0);
        job.Complete(Now);
        Assert.Throws<DomainException>(() => job.Fail("x", Now));
    }
}
