using ServiceRequestTracker.Api.DTOs;
using ServiceRequestTracker.Api.Enums;

namespace ServiceRequestTracker.Api.Services;

public enum ServiceResultStatus
{
    Success,
    NotFound,
    Forbidden,
    Conflict,
    ValidationError
}

public record ServiceResult<T>(
    ServiceResultStatus Status,
    T? Data = default,
    string? ErrorMessage = null)
{
    public static ServiceResult<T> Success(T data) => new(ServiceResultStatus.Success, data);
    public static ServiceResult<T> NotFound(string message) => new(ServiceResultStatus.NotFound, default, message);
    public static ServiceResult<T> Forbidden(string message) => new(ServiceResultStatus.Forbidden, default, message);
    public static ServiceResult<T> Conflict(string message) => new(ServiceResultStatus.Conflict, default, message);
    public static ServiceResult<T> Invalid(string message) => new(ServiceResultStatus.ValidationError, default, message);
}

public interface IServiceRequestService
{
    Task<ServiceResult<ServiceRequestResponseDto>> CreateAsync(
        CreateServiceRequestDto dto,
        string createdByUserId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ServiceRequestResponseDto>> GetAllAsync(
        string currentUserId,
        bool isAdmin,
        RequestStatus? statusFilter = null,
        int? categoryIdFilter = null,
        string? search = null,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ServiceRequestResponseDto>> GetByIdAsync(
        int id,
        string currentUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ServiceRequestResponseDto>> UpdateStatusAsync(
        int id,
        RequestStatus newStatus,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<IReadOnlyList<RequestCommentResponseDto>>> GetCommentsAsync(
        int requestId,
        string currentUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<RequestCommentResponseDto>> AddCommentAsync(
        int requestId,
        CreateRequestCommentDto dto,
        string currentUserId,
        bool isAdmin,
        CancellationToken cancellationToken = default);
}
