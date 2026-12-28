using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using ServiceRequestTracker.Api.Constants;
using ServiceRequestTracker.Api.Data;
using ServiceRequestTracker.Api.DTOs;
using ServiceRequestTracker.Api.Enums;
using ServiceRequestTracker.Api.Models;

namespace ServiceRequestTracker.Api.Services;

public class ServiceRequestService : IServiceRequestService
{
    private const string NotFoundMessage = "The requested service request was not found.";
    private const string ForbiddenMessage = "You do not have permission to access this service request.";
    private const int MaxAllocationAttempts = 5;

    private readonly ApplicationDbContext _dbContext;
    private readonly ITicketNumberService _ticketNumberService;
    private readonly TimeProvider _timeProvider;

    public ServiceRequestService(
        ApplicationDbContext dbContext,
        ITicketNumberService ticketNumberService,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _ticketNumberService = ticketNumberService;
        _timeProvider = timeProvider;
    }

    public async Task<ServiceResult<ServiceRequestResponseDto>> CreateAsync(
        CreateServiceRequestDto dto,
        string createdByUserId,
        CancellationToken cancellationToken = default)
    {
        var category = await _dbContext.RequestCategories
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == dto.CategoryId!.Value, cancellationToken);

        if (category is null)
        {
            return ServiceResult<ServiceRequestResponseDto>.Invalid("The selected category does not exist.");
        }

        if (!category.IsActive)
        {
            return ServiceResult<ServiceRequestResponseDto>.Invalid(
                "The selected category is inactive and cannot be used for new requests.");
        }

        var trimmedTitle = dto.Title!.Trim();
        var trimmedDescription = dto.Description!.Trim();
        var priority = dto.Priority!.Value;

        ServiceRequest? createdEntity = null;

        for (var attempt = 1; attempt <= MaxAllocationAttempts; attempt++)
        {
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var year = now.Year;

            ServiceRequest? candidate = null;
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

            try
            {
                // Allocate sequence number and persist request atomically inside the same transaction.
                var ticketNumber = await _ticketNumberService.AllocateNextTicketNumberAsync(year, cancellationToken);

                candidate = new ServiceRequest
                {
                    TicketNumber = ticketNumber,
                    Title = trimmedTitle,
                    Description = trimmedDescription,
                    Priority = priority,
                    CategoryId = category.Id,
                    // Server always controls initial status, ID, ticket number, owner, and UTC timestamps.
                    Status = RequestStatus.Open,
                    CreatedAt = now,
                    UpdatedAt = now,
                    CreatedByUserId = createdByUserId
                };

                _dbContext.ServiceRequests.Add(candidate);
                await _dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                createdEntity = candidate;
                break;
            }
            catch (Exception ex) when (attempt < MaxAllocationAttempts && IsTransientConcurrencyException(ex))
            {
                await transaction.RollbackAsync(cancellationToken);
                if (candidate is not null)
                {
                    _dbContext.Entry(candidate).State = EntityState.Detached;
                }

                // Short linear jitter backoff before retrying transient deadlock/lock contention.
                await Task.Delay(TimeSpan.FromMilliseconds(25 * attempt), cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                if (candidate is not null)
                {
                    _dbContext.Entry(candidate).State = EntityState.Detached;
                }
                throw;
            }
        }

        if (createdEntity is null)
        {
            throw new InvalidOperationException("Failed to allocate a unique ticket number after multiple attempts.");
        }

        var owner = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == createdByUserId)
            .Select(u => new { u.FullName, u.Email })
            .FirstOrDefaultAsync(cancellationToken);

        return ServiceResult<ServiceRequestResponseDto>.Success(
            MapToResponseDto(createdEntity, owner?.FullName, owner?.Email, category.Name));
    }

    public async Task<IReadOnlyList<ServiceRequestResponseDto>> GetAllAsync(
        string currentUserId,
        bool isAdmin,
        RequestStatus? statusFilter = null,
        int? categoryIdFilter = null,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        // 1. Base read-only IQueryable with navigation properties for single-query projection.
        IQueryable<ServiceRequest> query = _dbContext.ServiceRequests
            .AsNoTracking()
            .Include(r => r.CreatedByUser)
            .Include(r => r.Category);

        // 2. Apply role-based access and ownership restrictions first.
        if (!isAdmin)
        {
            query = query.Where(r => r.CreatedByUserId == currentUserId);
        }

        // 3. Apply role-scoped search conditions in SQL using escaped LIKE wildcards.
        if (!string.IsNullOrWhiteSpace(search))
        {
            var trimmedSearch = search.Trim();
            if (trimmedSearch.Length > ServiceRequestQueryDto.MaxSearchLength)
            {
                throw new ArgumentException(
                    $"Search query cannot exceed {ServiceRequestQueryDto.MaxSearchLength} characters.",
                    nameof(search));
            }

            var likePattern = BuildContainsLikePattern(trimmedSearch);

            if (isAdmin)
            {
                query = query.Where(r =>
                    EF.Functions.Like(r.TicketNumber.ToLower(), likePattern, "!") ||
                    EF.Functions.Like(r.Title.ToLower(), likePattern, "!") ||
                    EF.Functions.Like(r.Description.ToLower(), likePattern, "!") ||
                    (r.CreatedByUser != null && (
                        EF.Functions.Like(r.CreatedByUser.FullName.ToLower(), likePattern, "!") ||
                        (r.CreatedByUser.Email != null &&
                         EF.Functions.Like(r.CreatedByUser.Email.ToLower(), likePattern, "!")))));
            }
            else
            {
                // Employees can only search their own ticket numbers, request titles, and descriptions.
                query = query.Where(r =>
                    EF.Functions.Like(r.TicketNumber.ToLower(), likePattern, "!") ||
                    EF.Functions.Like(r.Title.ToLower(), likePattern, "!") ||
                    EF.Functions.Like(r.Description.ToLower(), likePattern, "!"));
            }
        }

        // 4. Apply existing status and category filters with AND semantics.
        if (statusFilter.HasValue)
        {
            query = query.Where(r => r.Status == statusFilter.Value);
        }

        if (categoryIdFilter.HasValue)
        {
            query = query.Where(r => r.CategoryId == categoryIdFilter.Value);
        }

        // 5. Apply deterministic sorting, project to DTO, and execute asynchronously.
        return await query
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .Select(r => new ServiceRequestResponseDto
            {
                Id = r.Id,
                TicketNumber = r.TicketNumber,
                Title = r.Title,
                Description = r.Description,
                Priority = r.Priority,
                Status = r.Status,
                CreatedAt = r.CreatedAt,
                UpdatedAt = r.UpdatedAt,
                CreatedByUserId = r.CreatedByUserId,
                CreatedByName = r.CreatedByUser != null ? r.CreatedByUser.FullName : null,
                CreatedByEmail = r.CreatedByUser != null ? r.CreatedByUser.Email : null,
                CategoryId = r.CategoryId,
                CategoryName = r.Category.Name
            })
            .ToListAsync(cancellationToken);
    }

    private static string BuildContainsLikePattern(string term)
    {
        // Use '!' as the SQL LIKE escape character so '%' and '_' and '\' are matched literally on both MySQL and SQLite.
        var escaped = term
            .ToLowerInvariant()
            .Replace("!", "!!", StringComparison.Ordinal)
            .Replace("%", "!%", StringComparison.Ordinal)
            .Replace("_", "!_", StringComparison.Ordinal);

        return $"%{escaped}%";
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
            .Include(r => r.Category)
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
            MapToResponseDto(entity, entity.CreatedByUser?.FullName, entity.CreatedByUser?.Email, entity.Category.Name));
    }

    public async Task<ServiceResult<ServiceRequestResponseDto>> UpdateStatusAsync(
        int id,
        RequestStatus newStatus,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.ServiceRequests
            .Include(r => r.CreatedByUser)
            .Include(r => r.Category)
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

        // TicketNumber is immutable and never regenerated on updates.
        entity.Status = newStatus;
        entity.UpdatedAt = _timeProvider.GetUtcNow().UtcDateTime;

        await _dbContext.SaveChangesAsync(cancellationToken);

        return ServiceResult<ServiceRequestResponseDto>.Success(
            MapToResponseDto(entity, entity.CreatedByUser?.FullName, entity.CreatedByUser?.Email, entity.Category.Name));
    }

    public async Task<ServiceResult<IReadOnlyList<RequestCommentResponseDto>>> GetCommentsAsync(
        int requestId,
        string currentUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var request = await _dbContext.ServiceRequests
            .AsNoTracking()
            .Where(r => r.Id == requestId)
            .Select(r => new { r.Id, r.CreatedByUserId })
            .FirstOrDefaultAsync(cancellationToken);

        if (request is null)
        {
            return ServiceResult<IReadOnlyList<RequestCommentResponseDto>>.NotFound(NotFoundMessage);
        }

        if (!isAdmin && !string.Equals(request.CreatedByUserId, currentUserId, StringComparison.Ordinal))
        {
            return ServiceResult<IReadOnlyList<RequestCommentResponseDto>>.Forbidden(ForbiddenMessage);
        }

        var comments = await _dbContext.RequestComments
            .AsNoTracking()
            .Where(c => c.ServiceRequestId == requestId)
            .OrderBy(c => c.CreatedAt)
            .ThenBy(c => c.Id)
            .Select(c => new RequestCommentResponseDto
            {
                Id = c.Id,
                ServiceRequestId = c.ServiceRequestId,
                UserId = c.UserId,
                UserName = c.User.FullName,
                Content = c.Content,
                CreatedAt = c.CreatedAt
            })
            .ToListAsync(cancellationToken);

        if (comments.Count > 0)
        {
            var userIds = comments.Select(c => c.UserId).Distinct().ToList();
            var roleRows = await _dbContext.UserRoles
                .AsNoTracking()
                .Where(ur => userIds.Contains(ur.UserId))
                .Join(
                    _dbContext.Roles.AsNoTracking(),
                    ur => ur.RoleId,
                    r => r.Id,
                    (ur, r) => new { ur.UserId, RoleName = r.Name })
                .ToListAsync(cancellationToken);

            var rolesByUserId = roleRows
                .Where(r => !string.IsNullOrWhiteSpace(r.RoleName))
                .GroupBy(r => r.UserId, StringComparer.Ordinal)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(x => x.RoleName!)
                        .OrderByDescending(name => string.Equals(name, Roles.Admin, StringComparison.OrdinalIgnoreCase))
                        .First(),
                    StringComparer.Ordinal);

            foreach (var comment in comments)
            {
                comment.UserRole = rolesByUserId.TryGetValue(comment.UserId, out var roleName)
                    ? roleName
                    : string.Empty;
            }
        }

        return ServiceResult<IReadOnlyList<RequestCommentResponseDto>>.Success(comments);
    }

    public async Task<ServiceResult<RequestCommentResponseDto>> AddCommentAsync(
        int requestId,
        CreateRequestCommentDto dto,
        string currentUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Content))
        {
            return ServiceResult<RequestCommentResponseDto>.Invalid("Comment content is required.");
        }

        var trimmedContent = dto.Content.Trim();
        if (trimmedContent.Length > CreateRequestCommentDto.MaxContentLength)
        {
            return ServiceResult<RequestCommentResponseDto>.Invalid(
                $"Comment cannot exceed {CreateRequestCommentDto.MaxContentLength} characters.");
        }

        var request = await _dbContext.ServiceRequests
            .AsNoTracking()
            .Where(r => r.Id == requestId)
            .Select(r => new { r.Id, r.CreatedByUserId })
            .FirstOrDefaultAsync(cancellationToken);

        if (request is null)
        {
            return ServiceResult<RequestCommentResponseDto>.NotFound(NotFoundMessage);
        }

        if (!isAdmin && !string.Equals(request.CreatedByUserId, currentUserId, StringComparison.Ordinal))
        {
            return ServiceResult<RequestCommentResponseDto>.Forbidden(ForbiddenMessage);
        }

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var comment = new RequestComment
        {
            ServiceRequestId = requestId,
            UserId = currentUserId,
            Content = trimmedContent,
            CreatedAt = now
        };

        _dbContext.RequestComments.Add(comment);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var authorName = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == currentUserId)
            .Select(u => u.FullName)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        var authorRole = await _dbContext.UserRoles
            .AsNoTracking()
            .Where(ur => ur.UserId == currentUserId)
            .Join(
                _dbContext.Roles.AsNoTracking(),
                ur => ur.RoleId,
                r => r.Id,
                (_, r) => r.Name)
            .Where(name => name != null)
            .OrderByDescending(name => name == Roles.Admin)
            .FirstOrDefaultAsync(cancellationToken)
            ?? (isAdmin ? Roles.Admin : Roles.Employee);

        return ServiceResult<RequestCommentResponseDto>.Success(new RequestCommentResponseDto
        {
            Id = comment.Id,
            ServiceRequestId = comment.ServiceRequestId,
            UserId = comment.UserId,
            UserName = authorName,
            UserRole = authorRole,
            Content = comment.Content,
            CreatedAt = comment.CreatedAt
        });
    }

    private static bool IsTransientConcurrencyException(Exception exception)
    {
        var current = exception;
        while (current is not null)
        {
            if (current is DbException dbEx)
            {
                var message = dbEx.Message;
                // MySQL deadlock (1213), lock wait timeout (1205), duplicate entry race (1062), SQLite busy/locked.
                if (message.Contains("deadlock", StringComparison.OrdinalIgnoreCase) ||
                    message.Contains("lock wait timeout", StringComparison.OrdinalIgnoreCase) ||
                    message.Contains("database is locked", StringComparison.OrdinalIgnoreCase) ||
                    message.Contains("SQLITE_BUSY", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            current = current.InnerException;
        }

        return false;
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
        string? createdByEmail,
        string categoryName) => new()
    {
        Id = entity.Id,
        TicketNumber = entity.TicketNumber,
        Title = entity.Title,
        Description = entity.Description,
        Priority = entity.Priority,
        Status = entity.Status,
        CreatedAt = entity.CreatedAt,
        UpdatedAt = entity.UpdatedAt,
        CreatedByUserId = entity.CreatedByUserId,
        CreatedByName = createdByName,
        CreatedByEmail = createdByEmail,
        CategoryId = entity.CategoryId,
        CategoryName = categoryName
    };
}
