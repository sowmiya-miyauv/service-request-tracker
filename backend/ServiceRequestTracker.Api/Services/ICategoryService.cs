using ServiceRequestTracker.Api.DTOs;

namespace ServiceRequestTracker.Api.Services;

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryResponseDto>> GetActiveAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CategoryResponseDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<CategoryResponseDto>> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<ServiceResult<CategoryResponseDto>> CreateAsync(CreateCategoryDto dto, CancellationToken cancellationToken = default);
    Task<ServiceResult<CategoryResponseDto>> UpdateAsync(int id, UpdateCategoryDto dto, CancellationToken cancellationToken = default);
    Task<ServiceResult<CategoryResponseDto>> UpdateStatusAsync(int id, bool isActive, CancellationToken cancellationToken = default);
}
