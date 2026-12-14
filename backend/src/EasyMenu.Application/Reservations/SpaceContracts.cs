using System.ComponentModel.DataAnnotations;
using EasyMenu.Domain.Reservations;

namespace EasyMenu.Application.Reservations;

// Request/response shapes of contracts/openapi.yaml (SpaceRequest, Space). Limits mirror the contract, so an
// out-of-range field is a 400 validation_failed keyed by the field. Weekdays travel as snake_case DayOfWeek names.

public sealed class SpaceRequest
{
    [Required]
    [StringLength(Space.NameMaxLength, MinimumLength = 1)]
    public string Name { get; init; } = string.Empty;

    [StringLength(Space.DescriptionMaxLength)]
    public string? Description { get; init; }

    [Range(Space.MinCapacity, Space.MaxCapacity)]
    public required int Capacity { get; init; }

    [Range(0, Space.MaxPriceCents)]
    public required long PriceCents { get; init; }

    public required bool IsActive { get; init; }

    /// <summary>Optional in the contract: omitted means on.</summary>
    public bool GuestListEnabled { get; init; } = true;

    /// <summary>At least one day, no repetitions (uniqueness is checked by <see cref="SpaceService"/>).</summary>
    [Required]
    [MinLength(1)]
    public IReadOnlyList<DayOfWeek> Weekdays { get; init; } = [];
}

public sealed class SpaceResponse
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    public string? Description { get; init; }

    /// <summary>Relative to the API root; null means the default image.</summary>
    public string? PhotoUrl { get; init; }

    public required int Capacity { get; init; }

    public required long PriceCents { get; init; }

    public required bool IsActive { get; init; }

    public required bool GuestListEnabled { get; init; }

    public required IReadOnlyList<DayOfWeek> Weekdays { get; init; }
}
