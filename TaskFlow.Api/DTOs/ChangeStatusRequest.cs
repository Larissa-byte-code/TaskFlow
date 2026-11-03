using System.ComponentModel.DataAnnotations;
using TaskFlow.Entities;

namespace TaskFlow.DTOs;

public class ChangeStatusRequest
{
    [EnumDataType(typeof(TaskItemStatus))]
    public TaskItemStatus ToStatus { get; set; }

    [MaxLength(1000)]
    public string? Reason { get; set; }
}