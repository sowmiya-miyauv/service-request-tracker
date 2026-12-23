using Microsoft.EntityFrameworkCore;
using ServiceRequestTracker.Api.Data;
using ServiceRequestTracker.Api.DTOs;
using ServiceRequestTracker.Api.Models;

namespace ServiceRequestTracker.Api.Services;

public class CategoryService : ICategoryService
{
    private const string NotFoundMessage = "The requested category was not found.";
    private const string DuplicateNameMessage = "A category with this name already exists.";
    private const string RequiredNameMessage = "Category name is required.";

    private readonly ApplicationDbContext _dbContext;

    public CategoryService(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<CategoryResponseDto>> GetActiveAsync(
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.RequestCategories
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .Select(c => new CategoryResponseDto
            {
                Id = c.Id,
                Name = c.Name,
                Description = c.Description,
                IsActive = c.IsActive,
                CreatedAt = c.CreatedAt,
                UpdatedAt = c.UpdatedAt
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CategoryResponseDto>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.RequestCategories
            .AsNoTracking()
            .OrderByDescending(c => c.IsActive)
            .ThenBy(c => c.Name)
            .Select(c => new CategoryResponseDto
            {
                Id = c.Id,
                Name = c.Name,
                Description = c.Description,
                IsActive = c.IsActive,
                CreatedAt = c.CreatedAt,
                UpdatedAt = c.UpdatedAt
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<ServiceResult<CategoryResponseDto>> GetByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var category = await _dbContext.RequestCategories
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

        if (category is null)
        {
            return ServiceResult<CategoryResponseDto>.NotFound(NotFoundMessage);
        }

        return ServiceResult<CategoryResponseDto>.Success(MapToDto(category));
    }

    public async Task<ServiceResult<CategoryResponseDto>> CreateAsync(
        CreateCategoryDto dto,
        CancellationToken cancellationToken = default)
    {
        var trimmedName = dto.Name?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            return ServiceResult<CategoryResponseDto>.Invalid(RequiredNameMessage);
        }

        var normalizedLower = trimmedName.ToLowerInvariant();
        var exists = await _dbContext.RequestCategories
            .AsNoTracking()
            .AnyAsync(c => c.Name.ToLower() == normalizedLower, cancellationToken);

        if (exists)
        {
            return ServiceResult<CategoryResponseDto>.Conflict(DuplicateNameMessage);
        }

        var now = DateTime.UtcNow;
        var entity = new RequestCategory
        {
            Name = trimmedName,
            Description = NormalizeDescription(dto.Description),
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        _dbContext.RequestCategories.Add(entity);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Protect against concurrent duplicate-name inserts violating the unique index.
            return ServiceResult<CategoryResponseDto>.Conflict(DuplicateNameMessage);
        }

        return ServiceResult<CategoryResponseDto>.Success(MapToDto(entity));
    }

    public async Task<ServiceResult<CategoryResponseDto>> UpdateAsync(
        int id,
        UpdateCategoryDto dto,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.RequestCategories
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

        if (entity is null)
        {
            return ServiceResult<CategoryResponseDto>.NotFound(NotFoundMessage);
        }

        var trimmedName = dto.Name?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            return ServiceResult<CategoryResponseDto>.Invalid(RequiredNameMessage);
        }

        var normalizedLower = trimmedName.ToLowerInvariant();
        var duplicateExists = await _dbContext.RequestCategories
            .AsNoTracking()
            .AnyAsync(c => c.Id != id && c.Name.ToLower() == normalizedLower, cancellationToken);

        if (duplicateExists)
        {
            return ServiceResult<CategoryResponseDto>.Conflict(DuplicateNameMessage);
        }

        entity.Name = trimmedName;
        entity.Description = NormalizeDescription(dto.Description);
        entity.UpdatedAt = DateTime.UtcNow;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return ServiceResult<CategoryResponseDto>.Conflict(DuplicateNameMessage);
        }

        return ServiceResult<CategoryResponseDto>.Success(MapToDto(entity));
    }

    public async Task<ServiceResult<CategoryResponseDto>> UpdateStatusAsync(
        int id,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.RequestCategories
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

        if (entity is null)
        {
            return ServiceResult<CategoryResponseDto>.NotFound(NotFoundMessage);
        }

        if (entity.IsActive != isActive)
        {
            entity.IsActive = isActive;
            entity.UpdatedAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return ServiceResult<CategoryResponseDto>.Success(MapToDto(entity));
    }

    private static string? NormalizeDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return null;
        }

        return description.Trim();
    }

    private static CategoryResponseDto MapToDto(RequestCategory entity) => new()
    {
        Id = entity.Id,
        Name = entity.Name,
        Description = entity.Description,
        IsActive = entity.IsActive,
        CreatedAt = entity.CreatedAt,
        UpdatedAt = entity.UpdatedAt
    };
}
