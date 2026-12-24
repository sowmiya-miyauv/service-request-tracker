using Microsoft.AspNetCore.Mvc;

namespace ServiceRequestTracker.Api.DTOs;

public class ServiceRequestQueryDto
{
    public const int MaxSearchLength = 150;

    [FromQuery(Name = "status")]
    public string? Status { get; set; }

    [FromQuery(Name = "categoryId")]
    public string? CategoryId { get; set; }

    [FromQuery(Name = "search")]
    public string? Search { get; set; }
}

