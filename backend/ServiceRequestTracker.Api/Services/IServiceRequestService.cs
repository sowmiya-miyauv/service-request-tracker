using ServiceRequestTracker.Api.DTOs;
using ServiceRequestTracker.Api.Enums;

namespace ServiceRequestTracker.Api.Services;

public enum ServiceResultStatus
{
    Success,
    NotFound,
    ValidationError
}

public record ServiceResult<T>(
    ServiceResultStatus Status,
    T? Data = default,
    string? ErrorMessage = null)
{
    public static ServiceResult<T> Success(T data) => new(ServiceResultStatus.Success, data);
    public static ServiceResult<T> NotFound(string message) => new(ServiceResultStatus.NotFound, default, message);
    public static ServiceResult<T> Invalid(string message) => new(ServiceResultStatus.ValidationError, default, message);
}

public interface IServiceRequestService
{
    Task<ServiceRequestResponseDto> CreateAsync(CreateServiceRequestDto dto, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ServiceRequestResponseDto>> GetAllAsync(RequestStatus? statusFilter = null, CancellationToken cancellationToken = default);
    Task<ServiceRequestResponseDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<ServiceResult<ServiceRequestResponseDto>> UpdateStatusAsync(int id, RequestStatus newStatus, CancellationToken cancellationToken = default);
}
