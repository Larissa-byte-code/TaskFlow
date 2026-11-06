using System.ComponentModel.DataAnnotations;
using TaskFlow.Entities;

namespace TaskFlow.DTOs;

public class AddProjectMemberRequest
{
    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; set; } = "";

    [EnumDataType(typeof(ProjectRole))]
    public ProjectRole Role { get; set; } = ProjectRole.Developpeur;
}