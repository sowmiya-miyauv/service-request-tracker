using System.ComponentModel.DataAnnotations;
using ServiceRequestTracker.Api.Enums;

namespace ServiceRequestTracker.Api.DTOs;

public class UpdateRequestStatusDto
{
    [Required(ErrorMessage = "Status must be Open, InProgress or Resolved.")]
    [EnumDataType(typeof(RequestStatus), ErrorMessage = "Status must be Open, InProgress or Resolved.")]
    public RequestStatus? Status { get; set; }
}
