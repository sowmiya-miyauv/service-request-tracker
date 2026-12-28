namespace ServiceRequestTracker.Api.DTOs;

public class RequestCommentResponseDto
{
    public int Id { get; set; }
    public int ServiceRequestId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string UserRole { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
