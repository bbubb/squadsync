using System.ComponentModel.DataAnnotations;

namespace SquadSync.Api.Memberships;

public sealed class CreateMembershipRequest
{
    [Required]
    public Guid? PersonId { get; init; }

    [Required]
    public string[]? TeamRoles { get; init; }
}
