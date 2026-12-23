using System.ComponentModel.DataAnnotations;
using ServiceRequestTracker.Api.Enums;

namespace ServiceRequestTracker.Api.DTOs;

public class CreateServiceRequestDto
{
    [Required(ErrorMessage = "Title is required.")]
    [MaxLength(150, ErrorMessage = "Title cannot exceed 150 characters.")]
    public string? Title { get; set; }

    [Required(ErrorMessage = "Description is required.")]
    [MaxLength(2000, ErrorMessage = "Description cannot exceed 2000 characters.")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Priority must be Low, Medium or High.")]
    [EnumDataType(typeof(RequestPriority), ErrorMessage = "Priority must be Low, Medium or High.")]
    public RequestPriority? Priority { get; set; }

    [Required(ErrorMessage = "Category is required.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select a valid category.")]
    public int? CategoryId { get; set; }
}
