using ServiceRequestTracker.Api.Enums;

namespace ServiceRequestTracker.Api.Models;

public class ServiceRequest
{
    public int Id { get; set; }
    public string TicketNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public RequestPriority Priority { get; set; }
    public RequestStatus Status { get; set; } = RequestStatus.Open;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Nullable at the database level so pre-authentication rows are preserved safely;
    // the service always populates this from the authenticated user's identity on creation.
    public string? CreatedByUserId { get; set; }
    public ApplicationUser? CreatedByUser { get; set; }

    public int CategoryId { get; set; }
    public RequestCategory Category { get; set; } = null!;

    public ICollection<RequestComment> Comments { get; set; } = new List<RequestComment>();
}
