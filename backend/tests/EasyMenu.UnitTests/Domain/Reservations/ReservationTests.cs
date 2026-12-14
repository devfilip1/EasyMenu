using EasyMenu.Domain.Common;
using EasyMenu.Domain.Reservations;
using FluentAssertions;

namespace EasyMenu.UnitTests.Domain.Reservations;

/// <summary>Reservation.Confirm (validation order, snapshot) and Cancel (002 data-model "Reservation").</summary>
public sealed class ReservationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid EstablishmentId = Guid.CreateVersion7();

    // December 2026: 9 = Wednesday (today), 10 = Thursday, 11 = Friday.
    private static readonly DateOnly Today = new(2026, 12, 9);
    private static readonly DateOnly MaxDate = Today.AddDays(60);
    private static readonly DateOnly Thursday = new(2026, 12, 10);
    private static readonly DateOnly Friday = new(2026, 12, 11);

    private const string Code = "K7P4QZ";
    private static readonly string Token = new('t', 43);

    private static Space Camarote(
        bool isActive = true, long priceCents = 50_000, IReadOnlyCollection<DayOfWeek>? weekdays = null, bool guestListEnabled = true) =>
        Space.Create(EstablishmentId, "Camarote 1", null, 12, priceCents, isActive, weekdays ?? [DayOfWeek.Friday, DayOfWeek.Saturday], Now,
            guestListEnabled);

    /// <summary>The reserver plus <paramref name="count"/> guests.</summary>
    private static IReadOnlyList<string> Guests(int count) => Enumerable.Range(1, count).Select(i => $"Convidado {i}").ToList();

    private static Space EveryDay() => Camarote(weekdays: Enum.GetValues<DayOfWeek>());

    private static Reservation Confirm(
        Space? space = null,
        DateOnly? date = null,
        int partySize = 10,
        IReadOnlyList<string>? guests = null,
        string customerName = "Maria",
        string phone = "(11) 98765-4321",
        string? paymentTransactionId = "fake_tx") =>
        Reservation.Confirm(space ?? Camarote(), date ?? Friday, Today, MaxDate, guests ?? Guests(Math.Max(partySize - 1, 0)), customerName, phone, Code, Token, paymentTransactionId, Now);

    private static void ShouldFailWith(Func<Reservation> act, string code) =>
        act.Should().Throw<DomainException>().Which.Code.Should().Be(code);

    // ------------------------------------------------------------------ confirm

    [Fact]
    public void Confirm_creates_a_confirmed_reservation_with_snapshot()
    {
        var space = Camarote();

        var reservation = Confirm(space: space, customerName: "  Maria  ");

        reservation.Id.Should().NotBe(Guid.Empty);
        reservation.EstablishmentId.Should().Be(EstablishmentId);
        reservation.SpaceId.Should().Be(space.Id);
        reservation.ReservationDate.Should().Be(Friday);
        reservation.PartySize.Should().Be(10);
        reservation.CustomerName.Should().Be("Maria");
        reservation.CustomerPhone.Should().Be("11987654321");
        reservation.SpaceNameSnapshot.Should().Be("Camarote 1");
        reservation.PriceCents.Should().Be(50_000);
        reservation.Status.Should().Be(ReservationStatus.Confirmed);
        reservation.Code.Should().Be(Code);
        reservation.PublicToken.Should().Be(Token);
        reservation.PaymentTransactionId.Should().Be("fake_tx");
        reservation.CreatedAt.Should().Be(Now);
        reservation.CancelledAt.Should().BeNull();
        reservation.CancellationReason.Should().BeNull();
        reservation.RefundedCents.Should().BeNull();
    }

    [Fact]
    public void Free_space_reservation_has_no_payment_transaction()
    {
        var reservation = Confirm(space: Camarote(priceCents: 0), paymentTransactionId: null);

        reservation.PriceCents.Should().Be(0);
        reservation.PaymentTransactionId.Should().BeNull();
    }

    [Fact]
    public void Later_changes_to_the_space_do_not_touch_the_reservation()
    {
        var space = Camarote();
        var reservation = Confirm(space: space);

        space.Update("Camarote Premium", null, 20, 90_000, true, [DayOfWeek.Friday]);

        reservation.SpaceNameSnapshot.Should().Be("Camarote 1");
        reservation.PriceCents.Should().Be(50_000);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(60)]
    public void Window_limits_are_inclusive(int daysFromToday)
    {
        Confirm(space: EveryDay(), date: Today.AddDays(daysFromToday)).ReservationDate.Should().Be(Today.AddDays(daysFromToday));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(12)]
    public void Party_size_from_one_to_capacity_is_accepted(int partySize)
    {
        Confirm(partySize: partySize).PartySize.Should().Be(partySize);
    }

    // ------------------------------------------------------------------ validation order

    [Fact]
    public void Inactive_space_is_space_unavailable_before_anything_else()
    {
        ShouldFailWith(() => Confirm(space: Camarote(isActive: false), date: Today.AddDays(-1), partySize: 999, phone: "x"), "space_unavailable");
    }

    [Fact]
    public void Deleted_space_is_space_unavailable()
    {
        var space = Camarote();
        space.Delete(Now);

        ShouldFailWith(() => Confirm(space: space), "space_unavailable");
    }

    [Fact]
    public void Date_before_today_is_invalid_reservation_date()
    {
        ShouldFailWith(() => Confirm(space: EveryDay(), date: Today.AddDays(-1)), "invalid_reservation_date");
    }

    [Fact]
    public void Date_after_the_window_is_invalid_reservation_date()
    {
        ShouldFailWith(() => Confirm(space: EveryDay(), date: Today.AddDays(61)), "invalid_reservation_date");
    }

    [Fact]
    public void Date_window_is_checked_before_the_weekday_and_the_rest()
    {
        // Thursday is disabled too, but the date is out of the window first.
        ShouldFailWith(() => Confirm(date: Thursday.AddDays(-7), partySize: 999, phone: "x"), "invalid_reservation_date");
    }

    [Fact]
    public void Disabled_weekday_is_date_not_available_before_party_size_and_phone()
    {
        ShouldFailWith(() => Confirm(date: Thursday, partySize: 999, phone: "x"), "date_not_available");
    }

    [Theory]
    [InlineData(13)]
    [InlineData(14)]
    public void Party_size_outside_one_to_capacity_is_party_size_exceeds_capacity(int partySize)
    {
        ShouldFailWith(() => Confirm(partySize: partySize, phone: "x"), "party_size_exceeds_capacity");
    }

    // ------------------------------------------------------------------ guest list

    [Fact]
    public void Party_size_is_the_reserver_plus_the_trimmed_guest_names()
    {
        var reservation = Confirm(guests: ["  Ana ", "Bruno"]);

        reservation.Guests.Should().Equal("Ana", "Bruno");
        reservation.PartySize.Should().Be(3);
    }

    [Fact]
    public void No_guests_is_a_party_of_one()
    {
        var reservation = Confirm(guests: []);

        reservation.Guests.Should().BeEmpty();
        reservation.PartySize.Should().Be(1);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_guest_name_is_rejected(string guest)
    {
        ShouldFailWith(() => Confirm(guests: ["Ana", guest]), "validation_failed");
    }

    [Fact]
    public void Guest_name_longer_than_sixty_characters_is_rejected()
    {
        ShouldFailWith(() => Confirm(guests: [new string('g', 61)]), "validation_failed");
    }

    [Fact]
    public void Space_without_guest_list_keeps_no_party_size_and_no_guests()
    {
        var reservation = Confirm(space: Camarote(guestListEnabled: false), guests: []);

        reservation.PartySize.Should().BeNull();
        reservation.Guests.Should().BeEmpty();
    }

    [Fact]
    public void Guests_for_a_space_without_guest_list_are_rejected()
    {
        ShouldFailWith(() => Confirm(space: Camarote(guestListEnabled: false), guests: ["Ana"]), "validation_failed");
    }

    [Theory]
    [InlineData("123")]
    [InlineData("+5511987654321")]
    [InlineData("01987654321")]
    public void Invalid_phone_is_invalid_phone(string phone)
    {
        ShouldFailWith(() => Confirm(phone: phone), "invalid_phone");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_customer_name_is_rejected(string customerName)
    {
        ShouldFailWith(() => Confirm(customerName: customerName), "validation_failed");
    }

    [Fact]
    public void Customer_name_longer_than_sixty_characters_is_rejected()
    {
        ShouldFailWith(() => Confirm(customerName: new string('m', 61)), "validation_failed");
    }

    // ------------------------------------------------------------------ cancel

    [Fact]
    public void Cancel_records_time_trimmed_reason_and_refund()
    {
        var reservation = Confirm();

        reservation.Cancel("  Cliente desistiu  ", Now.AddHours(2));

        reservation.Status.Should().Be(ReservationStatus.Cancelled);
        reservation.CancelledAt.Should().Be(Now.AddHours(2));
        reservation.CancellationReason.Should().Be("Cliente desistiu");
        reservation.RefundedCents.Should().Be(50_000, "a paid reservation is refunded in full");
    }

    [Fact]
    public void Cancelling_a_free_reservation_has_no_refund()
    {
        var reservation = Confirm(space: Camarote(priceCents: 0), paymentTransactionId: null);

        reservation.Cancel("Chuva", Now.AddHours(2));

        reservation.RefundedCents.Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_reason_is_cancellation_reason_required_and_changes_nothing(string? reason)
    {
        var reservation = Confirm();

        var act = () => reservation.Cancel(reason, Now.AddHours(2));

        act.Should().Throw<DomainException>().Which.Code.Should().Be("cancellation_reason_required");
        reservation.Status.Should().Be(ReservationStatus.Confirmed);
        reservation.CancelledAt.Should().BeNull();
        reservation.RefundedCents.Should().BeNull();
    }

    [Fact]
    public void Reason_longer_than_two_hundred_characters_is_rejected()
    {
        var reservation = Confirm();

        var act = () => reservation.Cancel(new string('r', 201), Now.AddHours(2));

        act.Should().Throw<DomainException>().Which.Code.Should().Be("validation_failed");
        reservation.Status.Should().Be(ReservationStatus.Confirmed);
    }

    [Fact]
    public void Cancelling_twice_is_reservation_already_cancelled_and_keeps_the_first_cancellation()
    {
        var reservation = Confirm();
        reservation.Cancel("Cliente desistiu", Now.AddHours(2));

        var act = () => reservation.Cancel("De novo", Now.AddHours(3));

        act.Should().Throw<DomainException>().Which.Code.Should().Be("reservation_already_cancelled");
        reservation.CancelledAt.Should().Be(Now.AddHours(2));
        reservation.CancellationReason.Should().Be("Cliente desistiu");
    }
}
