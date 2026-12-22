using Microsoft.EntityFrameworkCore;
using ServiceRequestTracker.Api.Data;
using ServiceRequestTracker.Api.DTOs;
using ServiceRequestTracker.Api.Enums;
using ServiceRequestTracker.Api.Models;

namespace ServiceRequestTracker.Api.Services;

public class ServiceRequestService : IServiceRequestService
{
    private const string NotFoundMessage = "The requested service request was not found.";

    private readonly ApplicationDbContext _dbContext;

    public ServiceRequestService(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ServiceRequestResponseDto> CreateAsync(
        CreateServiceRequestDto dto,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        var entity = new ServiceRequest
        {
            Title = dto.Title!.Trim(),
            Description = dto.Description!.Trim(),
            Priority = dto.Priority!.Value,
            // Server always controls initial status, ID, and UTC timestamps.
            Status = RequestStatus.Open,
            CreatedAt = now,
            UpdatedAt = now
        };

        _dbContext.ServiceRequests.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return MapToResponseDto(entity);
    }

    public async Task<IReadOnlyList<ServiceRequestResponseDto>> GetAllAsync(
        RequestStatus? statusFilter = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<ServiceRequest> query = _dbContext.ServiceRequests.AsNoTracking();

        if (statusFilter.HasValue)
        {
            query = query.Where(r => r.Status == statusFilter.Value);
        }

        // Order by Id descending as a deterministic tie-breaker when timestamps match.
        return await query
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .Select(r => new ServiceRequestResponseDto
            {
                Id = r.Id,
                Title = r.Title,
                Description = r.Description,
                Priority = r.Priority,
                Status = r.Status,
                CreatedAt = r.CreatedAt,
                UpdatedAt = r.UpdatedAt
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<ServiceRequestResponseDto?> GetByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.ServiceRequests
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        return entity is null ? null : MapToResponseDto(entity);
    }

    public async Task<ServiceResult<ServiceRequestResponseDto>> UpdateStatusAsync(
        int id,
        RequestStatus newStatus,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.ServiceRequests
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (entity is null)
        {
            return ServiceResult<ServiceRequestResponseDto>.NotFound(NotFoundMessage);
        }

        var transitionError = ValidateStatusTransition(entity.Status, newStatus);
        if (transitionError is not null)
        {
            return ServiceResult<ServiceRequestResponseDto>.Invalid(transitionError);
        }

        entity.Status = newStatus;
        entity.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);

        return ServiceResult<ServiceRequestResponseDto>.Success(MapToResponseDto(entity));
    }

    private static string? ValidateStatusTransition(RequestStatus currentStatus, RequestStatus targetStatus)
    {
        if (currentStatus == targetStatus)
        {
            return $"The request is already in {currentStatus} status.";
        }

        return (currentStatus, targetStatus) switch
        {
            (RequestStatus.Open, RequestStatus.InProgress) => null,
            (RequestStatus.InProgress, RequestStatus.Resolved) => null,
            (RequestStatus.Open, RequestStatus.Resolved) =>
                "A request cannot transition directly from Open to Resolved.",
            (RequestStatus.InProgress, RequestStatus.Open) =>
                "A request cannot transition backward from InProgress to Open.",
            (RequestStatus.Resolved, _) =>
                "Resolved requests are final and cannot transition to another status.",
            _ => $"Invalid status transition from {currentStatus} to {targetStatus}."
        };
    }

    private static ServiceRequestResponseDto MapToResponseDto(ServiceRequest entity) => new()
    {
        Id = entity.Id,
        Title = entity.Title,
        Description = entity.Description,
        Priority = entity.Priority,
        Status = entity.Status,
        CreatedAt = entity.CreatedAt,
        UpdatedAt = entity.UpdatedAt
    };
}
