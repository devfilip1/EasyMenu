using EasyMenu.Domain.Establishments;
using EasyMenu.Domain.Reservations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EasyMenu.Infrastructure.Persistence.Configurations;

internal sealed class SpaceConfiguration : IEntityTypeConfiguration<Space>
{
    /// <summary>Named query filter hiding soft-deleted spaces; combined with the tenant filter of <see cref="AppDbContext"/>.</summary>
    public const string SoftDeleteFilter = "soft_delete";

    public void Configure(EntityTypeBuilder<Space> builder)
    {
        builder.ToTable("spaces", table =>
        {
            table.HasCheckConstraint("ck_spaces_weekdays_mask", "weekdays_mask BETWEEN 1 AND 127");
            table.HasCheckConstraint("ck_spaces_capacity", $"capacity BETWEEN {Space.MinCapacity} AND {Space.MaxCapacity}");
            table.HasCheckConstraint("ck_spaces_price_cents", "price_cents >= 0");
        });
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Name).HasMaxLength(Space.NameMaxLength).IsRequired();
        builder.Property(s => s.Description).HasMaxLength(Space.DescriptionMaxLength);
        builder.Property(s => s.PhotoPath).HasMaxLength(Space.PhotoPathMaxLength);
        builder.Property<short>("WeekdaysMask").HasColumnName("weekdays_mask");
        builder.Ignore(s => s.Weekdays);
        builder.Ignore(s => s.IsBookable);

        // Principal of the composite tenant FK from reservations (constitution III, defence in depth).
        builder.HasAlternateKey(s => new { s.EstablishmentId, s.Id });
        builder.HasIndex(s => new { s.EstablishmentId, s.DeletedAt });
        builder.HasOne<Establishment>().WithMany().HasForeignKey(s => s.EstablishmentId).OnDelete(DeleteBehavior.Restrict);

        // Public queries that bypass the filters must repeat DeletedAt == null (002 data-model).
        builder.HasQueryFilter(SoftDeleteFilter, s => s.DeletedAt == null);
    }
}
