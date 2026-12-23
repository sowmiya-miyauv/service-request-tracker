using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ServiceRequestTracker.Api.Data;

namespace ServiceRequestTracker.Api.Services;

public class TicketNumberService : ITicketNumberService
{
    private const string TicketPrefix = "SR";

    private readonly ApplicationDbContext _dbContext;

    public TicketNumberService(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public string FormatTicketNumber(int year, long sequenceNumber)
    {
        if (year is < 1 or > 9999)
        {
            throw new ArgumentOutOfRangeException(nameof(year), "Year must be between 1 and 9999.");
        }

        if (sequenceNumber < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(sequenceNumber), "Sequence number must be positive.");
        }

        // D4 guarantees a minimum of 4 digits without truncating values > 9999 (e.g., SR-2026-10000).
        return $"{TicketPrefix}-{year:D4}-{sequenceNumber:D4}";
    }

    public async Task<string> AllocateNextTicketNumberAsync(int year, CancellationToken cancellationToken = default)
    {
        var sequenceNumber = _dbContext.Database.IsMySql()
            ? await AllocateNextMySqlAsync(year, cancellationToken)
            : await AllocateNextSqliteAsync(year, cancellationToken);

        return FormatTicketNumber(year, sequenceNumber);
    }

    private async Task<long> AllocateNextMySqlAsync(int year, CancellationToken cancellationToken)
    {
        var connection = _dbContext.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        var currentTransaction = _dbContext.Database.CurrentTransaction?.GetDbTransaction();

        await using var command = connection.CreateCommand();
        command.Transaction = currentTransaction;
        // Atomic MySQL upsert: serializes concurrent year initialization and increments on the PK lock.
        // LAST_INSERT_ID() is connection-scoped and safe across concurrent requests.
        command.CommandText = @"
            INSERT INTO `ticket_sequences` (`Year`, `LastNumber`)
            VALUES (@year, LAST_INSERT_ID(1))
            ON DUPLICATE KEY UPDATE `LastNumber` = LAST_INSERT_ID(`LastNumber` + 1);
            SELECT LAST_INSERT_ID();
        ";

        var yearParam = command.CreateParameter();
        yearParam.ParameterName = "@year";
        yearParam.DbType = DbType.Int32;
        yearParam.Value = year;
        command.Parameters.Add(yearParam);

        var scalar = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt64(scalar);
    }

    private async Task<long> AllocateNextSqliteAsync(int year, CancellationToken cancellationToken)
    {
        var connection = _dbContext.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        var currentTransaction = _dbContext.Database.CurrentTransaction?.GetDbTransaction();

        await using var command = connection.CreateCommand();
        command.Transaction = currentTransaction;
        command.CommandText = @"
            INSERT INTO ""ticket_sequences"" (""Year"", ""LastNumber"")
            VALUES (@year, 1)
            ON CONFLICT (""Year"") DO UPDATE SET ""LastNumber"" = ""LastNumber"" + 1
            RETURNING ""LastNumber"";
        ";

        var yearParam = command.CreateParameter();
        yearParam.ParameterName = "@year";
        yearParam.DbType = DbType.Int32;
        yearParam.Value = year;
        command.Parameters.Add(yearParam);

        var scalar = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt64(scalar);
    }
}
