using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CustomerImport.Infrastructure.Persistence;

/// <summary>
/// Büyük veri hacimlerinde EF Core'un satır satır INSERT yerine SQL Server'ın
/// <see cref="SqlBulkCopy"/> özelliğini kullanarak toplu yazım yapar.
/// DbContext ile aynı bağlantıyı kullanır.
/// </summary>
public sealed class SqlBulkWriter(AppDbContext db)
{
    private const int BulkCopyTimeoutSeconds = 600;

    public async Task WriteAsync(string tableName, DataTable data, CancellationToken cancellationToken)
    {
        if (data.Rows.Count == 0) return;

        if (db.Database.GetDbConnection() is not SqlConnection connection)
            throw new InvalidOperationException("Toplu yazım yalnızca SQL Server bağlantısı ile desteklenir.");

        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere)
            await connection.OpenAsync(cancellationToken);

        try
        {
            var transaction = db.Database.CurrentTransaction?.GetDbTransaction() as SqlTransaction;

            // CheckConstraints: benzersiz indeks/foreign key ihlalinde parti reddedilir (veri bütünlüğü).
            using var bulkCopy = new SqlBulkCopy(connection, SqlBulkCopyOptions.CheckConstraints, transaction)
            {
                DestinationTableName = $"[dbo].[{tableName}]",
                BatchSize = data.Rows.Count,
                BulkCopyTimeout = BulkCopyTimeoutSeconds,
                EnableStreaming = true
            };

            foreach (DataColumn column in data.Columns)
                bulkCopy.ColumnMappings.Add(column.ColumnName, column.ColumnName);

            await bulkCopy.WriteToServerAsync(data, cancellationToken);
        }
        finally
        {
            if (openedHere)
                await connection.CloseAsync();
        }
    }
}
