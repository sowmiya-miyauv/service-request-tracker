using System.ComponentModel.DataAnnotations;

namespace ServiceRequestTracker.Api.DTOs;

public class CreateRequestCommentDto
{
    public const int MaxContentLength = 2000;

    [Required(ErrorMessage = "Comment content is required.")]
    [MaxLength(MaxContentLength, ErrorMessage = "Comment cannot exceed 2000 characters.")]
    public string? Content { get; set; }
}
