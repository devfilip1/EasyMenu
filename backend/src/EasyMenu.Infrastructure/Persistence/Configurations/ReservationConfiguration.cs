using EasyMenu.Application.Common;
using EasyMenu.Domain.Establishments;
using EasyMenu.Domain.Orders;
using EasyMenu.Domain.Reservations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EasyMenu.Infrastructure.Persistence.Configurations;

internal sealed class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
{
    /// <summary>Shadow concurrency token mapped by Npgsql to the PostgreSQL <c>xmin</c> system column.</summary>
    public const string VersionProperty = "Version";

    public void Configure(EntityTypeBuilder<Reservation> builder)
    {
        builder.ToTable("reservations");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.PublicToken).HasMaxLength(PublicToken.Length).IsFixedLength().IsRequired();
        builder.Property(r => r.Code).HasMaxLength(ReservationCode.Length).IsFixedLength().IsRequired();
        builder.Property(r => r.CustomerName).HasMaxLength(Reservation.CustomerNameMaxLength).IsRequired();
        builder.Property(r => r.CustomerPhone).HasMaxLength(BrazilianPhone.MaxLength).IsRequired();
        builder.Property(r => r.SpaceNameSnapshot).HasMaxLength(Space.NameMaxLength).IsRequired();
        builder.Property(r => r.Status).HasMaxLength(20).IsRequired();
        builder.Property(r => r.PaymentTransactionId).HasMaxLength(100);
        // text[]; the migration gives existing rows an empty list.
        builder.Property(r => r.Guests).HasColumnType("text[]").IsRequired();
        builder.Property(r => r.CancellationReason).HasMaxLength(Reservation.CancellationReasonMaxLength);
        builder.Property<uint>(VersionProperty).IsRowVersion();

        // One confirmed reservation per space and date; a cancelled one frees the date (23505 → space_already_reserved).
        builder.HasIndex(r => new { r.SpaceId, r.ReservationDate })
            .IsUnique()
            .HasFilter("status = 'confirmed'")
            .HasDatabaseName(UniqueConstraints.ReservationSpaceDateConfirmed);
        // Codes are never reused in an establishment, cancelled reservations included (collisions are retried).
        builder.HasIndex(r => new { r.EstablishmentId, r.Code })
            .IsUnique()
            .HasDatabaseName(UniqueConstraints.ReservationEstablishmentCode);
        builder.HasIndex(r => r.PublicToken).IsUnique().HasDatabaseName(UniqueConstraints.ReservationPublicToken);
        builder.HasIndex(r => new { r.EstablishmentId, r.ReservationDate, r.CreatedAt });

        builder.HasOne<Establishment>().WithMany().HasForeignKey(r => r.EstablishmentId).OnDelete(DeleteBehavior.Restrict);
        // Composite FK: a reservation can only point to a space of its own establishment.
        builder.HasOne<Space>().WithMany()
            .HasForeignKey(r => new { r.EstablishmentId, r.SpaceId })
            .HasPrincipalKey(s => new { s.EstablishmentId, s.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
