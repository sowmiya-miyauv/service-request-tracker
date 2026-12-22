using Microsoft.EntityFrameworkCore;
using ServiceRequestTracker.Api.Data;
using ServiceRequestTracker.Api.DTOs;
using ServiceRequestTracker.Api.Enums;
using ServiceRequestTracker.Api.Models;

namespace ServiceRequestTracker.Api.Services;

public class ServiceRequestService : IServiceRequestService
{
    private const string NotFoundMessage = "The requested service request was not found.";
    private const string ForbiddenMessage = "You do not have permission to access this service request.";

    private readonly ApplicationDbContext _dbContext;

    public ServiceRequestService(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ServiceRequestResponseDto> CreateAsync(
        CreateServiceRequestDto dto,
        string createdByUserId,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        var entity = new ServiceRequest
        {
            Title = dto.Title!.Trim(),
            Description = dto.Description!.Trim(),
            Priority = dto.Priority!.Value,
            // Server always controls initial status, ID, owner, and UTC timestamps.
            Status = RequestStatus.Open,
            CreatedAt = now,
            UpdatedAt = now,
            CreatedByUserId = createdByUserId
        };

        _dbContext.ServiceRequests.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var owner = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == createdByUserId)
            .Select(u => new { u.FullName, u.Email })
            .FirstOrDefaultAsync(cancellationToken);

        return MapToResponseDto(entity, owner?.FullName, owner?.Email);
    }

    public async Task<IReadOnlyList<ServiceRequestResponseDto>> GetAllAsync(
        string currentUserId,
        bool isAdmin,
        RequestStatus? statusFilter = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<ServiceRequest> query = _dbContext.ServiceRequests
            .AsNoTracking()
            .Include(r => r.CreatedByUser);

        if (!isAdmin)
        {
            query = query.Where(r => r.CreatedByUserId == currentUserId);
        }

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
                UpdatedAt = r.UpdatedAt,
                CreatedByUserId = r.CreatedByUserId,
                CreatedByName = r.CreatedByUser != null ? r.CreatedByUser.FullName : null,
                CreatedByEmail = r.CreatedByUser != null ? r.CreatedByUser.Email : null
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<ServiceResult<ServiceRequestResponseDto>> GetByIdAsync(
        int id,
        string currentUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.ServiceRequests
            .AsNoTracking()
            .Include(r => r.CreatedByUser)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (entity is null)
        {
            return ServiceResult<ServiceRequestResponseDto>.NotFound(NotFoundMessage);
        }

        if (!isAdmin && !string.Equals(entity.CreatedByUserId, currentUserId, StringComparison.Ordinal))
        {
            return ServiceResult<ServiceRequestResponseDto>.Forbidden(ForbiddenMessage);
        }

        return ServiceResult<ServiceRequestResponseDto>.Success(
            MapToResponseDto(entity, entity.CreatedByUser?.FullName, entity.CreatedByUser?.Email));
    }

    public async Task<ServiceResult<ServiceRequestResponseDto>> UpdateStatusAsync(
        int id,
        RequestStatus newStatus,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.ServiceRequests
            .Include(r => r.CreatedByUser)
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

        return ServiceResult<ServiceRequestResponseDto>.Success(
            MapToResponseDto(entity, entity.CreatedByUser?.FullName, entity.CreatedByUser?.Email));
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

    private static ServiceRequestResponseDto MapToResponseDto(
        ServiceRequest entity,
        string? createdByName,
        string? createdByEmail) => new()
    {
        Id = entity.Id,
        Title = entity.Title,
        Description = entity.Description,
        Priority = entity.Priority,
        Status = entity.Status,
        CreatedAt = entity.CreatedAt,
        UpdatedAt = entity.UpdatedAt,
        CreatedByUserId = entity.CreatedByUserId,
        CreatedByName = createdByName,
        CreatedByEmail = createdByEmail
    };
}
