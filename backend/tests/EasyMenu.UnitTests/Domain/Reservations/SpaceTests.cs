using EasyMenu.Domain.Common;
using EasyMenu.Domain.Reservations;
using FluentAssertions;

namespace EasyMenu.UnitTests.Domain.Reservations;

/// <summary>Space (002 data-model): name, description, capacity, price, weekdays, availability and soft delete.</summary>
public sealed class SpaceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid EstablishmentId = Guid.CreateVersion7();
    private static readonly DayOfWeek[] FridayAndSaturday = [DayOfWeek.Friday, DayOfWeek.Saturday];

    // December 2026: 9 = Wednesday, 10 = Thursday, 11 = Friday, 12 = Saturday, 13 = Sunday.
    private static readonly DateOnly Thursday = new(2026, 12, 10);
    private static readonly DateOnly Friday = new(2026, 12, 11);
    private static readonly DateOnly Saturday = new(2026, 12, 12);

    private static Space NewSpace(
        string name = "Camarote 1",
        string? description = "Vista para o palco",
        int capacity = 12,
        long priceCents = 50_000,
        bool isActive = true,
        IReadOnlyCollection<DayOfWeek>? weekdays = null) =>
        Space.Create(EstablishmentId, name, description, capacity, priceCents, isActive, weekdays ?? FridayAndSaturday, Now);

    [Fact]
    public void Create_sets_every_field()
    {
        var space = NewSpace();

        space.Id.Should().NotBe(Guid.Empty);
        space.EstablishmentId.Should().Be(EstablishmentId);
        space.Name.Should().Be("Camarote 1");
        space.Description.Should().Be("Vista para o palco");
        space.PhotoPath.Should().BeNull();
        space.Capacity.Should().Be(12);
        space.PriceCents.Should().Be(50_000);
        space.IsActive.Should().BeTrue();
        space.Weekdays.Should().BeEquivalentTo(FridayAndSaturday);
        space.CreatedAt.Should().Be(Now);
        space.DeletedAt.Should().BeNull();
        space.GuestListEnabled.Should().BeTrue("the guest list is on by default");
    }

    [Fact]
    public void Guest_list_can_be_disabled_on_create_and_toggled_on_update()
    {
        var space = Space.Create(EstablishmentId, "Mesa", null, 4, 0, true, FridayAndSaturday, Now, guestListEnabled: false);
        space.GuestListEnabled.Should().BeFalse();

        space.Update("Mesa", null, 4, 0, true, FridayAndSaturday, guestListEnabled: true);

        space.GuestListEnabled.Should().BeTrue();
    }

    // ------------------------------------------------------------------ name

    [Fact]
    public void Name_is_trimmed()
    {
        NewSpace(name: "  Camarote 1  ").Name.Should().Be("Camarote 1");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(80)]
    public void Name_length_limits_are_inclusive(int length)
    {
        var name = new string('x', length);

        NewSpace(name: name).Name.Should().Be(name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_name_is_rejected(string name)
    {
        var act = () => NewSpace(name: name);

        act.Should().Throw<DomainException>().Which.Code.Should().Be("validation_failed");
    }

    [Fact]
    public void Name_longer_than_eighty_characters_is_rejected()
    {
        var act = () => NewSpace(name: new string('x', 81));

        act.Should().Throw<DomainException>().Which.Code.Should().Be("validation_failed");
    }

    // ------------------------------------------------------------------ description

    [Fact]
    public void Description_is_trimmed()
    {
        NewSpace(description: "  Vista  ").Description.Should().Be("Vista");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_description_becomes_null(string? description)
    {
        NewSpace(description: description).Description.Should().BeNull();
    }

    [Fact]
    public void Description_limit_of_five_hundred_applies_after_trim()
    {
        var description = new string('d', 500);

        NewSpace(description: $"  {description}  ").Description.Should().Be(description);
        var act = () => NewSpace(description: new string('d', 501));
        act.Should().Throw<DomainException>().Which.Code.Should().Be("validation_failed");
    }

    // ------------------------------------------------------------------ capacity and price

    [Theory]
    [InlineData(1)]
    [InlineData(500)]
    public void Capacity_limits_are_inclusive(int capacity)
    {
        NewSpace(capacity: capacity).Capacity.Should().Be(capacity);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(501)]
    public void Capacity_outside_one_to_five_hundred_is_invalid_capacity(int capacity)
    {
        var act = () => NewSpace(capacity: capacity);

        act.Should().Throw<DomainException>().Which.Code.Should().Be("invalid_capacity");
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    [InlineData(10_000_000L)]
    public void Price_from_zero_to_ten_million_is_accepted(long priceCents)
    {
        NewSpace(priceCents: priceCents).PriceCents.Should().Be(priceCents);
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(10_000_001L)]
    public void Price_outside_the_range_is_invalid_space_price(long priceCents)
    {
        var act = () => NewSpace(priceCents: priceCents);

        act.Should().Throw<DomainException>().Which.Code.Should().Be("invalid_space_price");
    }

    // ------------------------------------------------------------------ weekdays

    [Fact]
    public void Empty_weekdays_is_invalid_weekdays()
    {
        var act = () => NewSpace(weekdays: []);

        act.Should().Throw<DomainException>().Which.Code.Should().Be("invalid_weekdays");
    }

    [Fact]
    public void Repeated_weekdays_collapse_into_a_set()
    {
        NewSpace(weekdays: [DayOfWeek.Friday, DayOfWeek.Friday]).Weekdays.Should().BeEquivalentTo([DayOfWeek.Friday]);
    }

    [Fact]
    public void Weekday_mask_round_trips_for_every_combination()
    {
        for (short mask = 1; mask <= 127; mask++)
        {
            var days = Weekdays.FromMask(mask);
            Weekdays.ToMask(days).Should().Be(mask, "mask {0} must round-trip", mask);
        }
    }

    [Fact]
    public void Weekday_bits_follow_day_of_week()
    {
        Weekdays.ToMask([DayOfWeek.Sunday]).Should().Be(1);
        Weekdays.ToMask([DayOfWeek.Saturday]).Should().Be(64);
        Weekdays.ToMask([DayOfWeek.Friday, DayOfWeek.Saturday]).Should().Be(32 + 64);
        Weekdays.ToMask(Enum.GetValues<DayOfWeek>()).Should().Be(127);
        Weekdays.FromMask(32 + 64).Should().BeEquivalentTo(FridayAndSaturday);
    }

    // ------------------------------------------------------------------ availability

    [Fact]
    public void Accepts_reservations_on_enabled_weekdays_when_active()
    {
        var space = NewSpace();

        space.AcceptsReservationsOn(Friday).Should().BeTrue();
        space.AcceptsReservationsOn(Saturday).Should().BeTrue();
        space.AcceptsReservationsOn(Thursday).Should().BeFalse();
    }

    [Fact]
    public void Inactive_space_accepts_no_reservation()
    {
        NewSpace(isActive: false).AcceptsReservationsOn(Friday).Should().BeFalse();
    }

    [Fact]
    public void Deleted_space_accepts_no_reservation()
    {
        var space = NewSpace();

        space.Delete(Now);

        space.AcceptsReservationsOn(Friday).Should().BeFalse();
    }

    // ------------------------------------------------------------------ update and delete

    [Fact]
    public void Update_replaces_every_editable_field()
    {
        var space = NewSpace();

        space.Update(" Mesa VIP ", "  ", 6, 0, false, [DayOfWeek.Monday]);

        space.Name.Should().Be("Mesa VIP");
        space.Description.Should().BeNull();
        space.Capacity.Should().Be(6);
        space.PriceCents.Should().Be(0);
        space.IsActive.Should().BeFalse();
        space.Weekdays.Should().BeEquivalentTo([DayOfWeek.Monday]);
    }

    [Fact]
    public void Rejected_update_changes_nothing()
    {
        var space = NewSpace();

        var act = () => space.Update("Novo nome", null, 501, 100, true, [DayOfWeek.Monday]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be("invalid_capacity");
        space.Name.Should().Be("Camarote 1");
        space.Capacity.Should().Be(12);
        space.Weekdays.Should().BeEquivalentTo(FridayAndSaturday);
    }

    [Fact]
    public void Delete_records_deleted_at()
    {
        var space = NewSpace();

        space.Delete(Now.AddHours(1));

        space.DeletedAt.Should().Be(Now.AddHours(1));
    }
}
