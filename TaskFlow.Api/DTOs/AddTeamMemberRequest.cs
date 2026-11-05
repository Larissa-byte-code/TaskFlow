using System.ComponentModel.DataAnnotations;
using TaskFlow.Entities;

namespace TaskFlow.DTOs;

public class AddTeamMemberRequest
{
    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; set; } = "";

    [EnumDataType(typeof(TeamRole))]
    public TeamRole Role { get; set; } = TeamRole.Membre;
}