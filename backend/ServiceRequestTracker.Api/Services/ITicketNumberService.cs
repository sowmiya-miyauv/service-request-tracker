namespace ServiceRequestTracker.Api.Services;

public interface ITicketNumberService
{
    string FormatTicketNumber(int year, long sequenceNumber);

    /// <summary>
    /// Atomically allocates the next ticket number for the specified UTC calendar year.
    /// Must be called within an active database transaction so sequence allocation and
    /// request creation succeed or roll back together.
    /// </summary>
    Task<string> AllocateNextTicketNumberAsync(int year, CancellationToken cancellationToken = default);
}
