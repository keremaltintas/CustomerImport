using CustomerImport.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomerImport.Infrastructure.Persistence.Configurations;

/// <summary>
/// Tablo ve kolon adları <see cref="SqlBulkWriter"/> ile toplu yazımda birebir kullanıldığı için
/// açıkça tanımlanmıştır. Değiştirilirse <see cref="Repositories.CustomerRepository"/> ve
/// <see cref="Repositories.ImportErrorRepository"/> içindeki kolon listeleri de güncellenmelidir.
/// </summary>
internal static class Tables
{
    public const string Customers = "Customers";
    public const string ImportJobs = "ImportJobs";
    public const string ImportErrors = "ImportErrors";
}

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> b)
    {
        b.ToTable(Tables.Customers);
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.CustomerNumber).HasMaxLength(50).IsRequired();
        b.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
        b.Property(x => x.LastName).HasMaxLength(100).IsRequired();
        b.Property(x => x.NationalId).HasMaxLength(11).IsFixedLength().IsUnicode(false).IsRequired();
        b.Property(x => x.Email).HasMaxLength(254).IsRequired();
        b.Property(x => x.Phone).HasMaxLength(20).IsUnicode(false);
        b.Property(x => x.BirthDate).HasColumnType("date");
        b.Property(x => x.RegisteredAt).HasColumnType("datetime2(0)");
        b.Property(x => x.ImportedAt).HasColumnType("datetime2(3)");

        // Mükerrer kaydın veritabanı seviyesindeki son savunma hattı
        b.HasIndex(x => x.CustomerNumber).IsUnique();
        b.HasIndex(x => x.NationalId).IsUnique();
        b.HasIndex(x => x.Email);
        b.HasIndex(x => x.SourceImportJobId);

        b.HasOne<ImportJob>().WithMany().HasForeignKey(x => x.SourceImportJobId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ImportJobConfiguration : IEntityTypeConfiguration<ImportJob>
{
    public void Configure(EntityTypeBuilder<ImportJob> b)
    {
        b.ToTable(Tables.ImportJobs);
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.TransactionNumber).HasMaxLength(40).IsUnicode(false).IsRequired();
        b.Property(x => x.FileName).HasMaxLength(255).IsRequired();
        b.Property(x => x.StoredFilePath).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsUnicode(false);
        b.Property(x => x.FailureReason).HasMaxLength(ImportJob.MaxFailureReasonLength);
        b.Property(x => x.UploadedAt).HasColumnType("datetime2(3)");
        b.Property(x => x.StartedAt).HasColumnType("datetime2(3)");
        b.Property(x => x.CompletedAt).HasColumnType("datetime2(3)");

        b.Ignore(x => x.Duration);
        b.Ignore(x => x.IsFinished);

        b.HasIndex(x => x.TransactionNumber).IsUnique();
        b.HasIndex(x => x.UploadedAt);
        b.HasIndex(x => x.Status);
    }
}

internal sealed class ImportErrorConfiguration : IEntityTypeConfiguration<ImportError>
{
    public void Configure(EntityTypeBuilder<ImportError> b)
    {
        b.ToTable(Tables.ImportErrors);
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.ErrorType).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        b.Property(x => x.ErrorMessage).HasMaxLength(ImportError.MaxMessageLength).IsRequired();
        b.Property(x => x.CustomerNumber).HasMaxLength(ImportError.MaxKeyLength);
        b.Property(x => x.NationalId).HasMaxLength(ImportError.MaxKeyLength);
        b.Property(x => x.RawData).HasMaxLength(ImportError.MaxRawDataLength);
        b.Property(x => x.CreatedAt).HasColumnType("datetime2(3)");

        b.HasIndex(x => new { x.ImportJobId, x.RowNumber });
        b.HasIndex(x => new { x.ImportJobId, x.ErrorType });

        b.HasOne<ImportJob>().WithMany().HasForeignKey(x => x.ImportJobId).OnDelete(DeleteBehavior.Cascade);
    }
}
