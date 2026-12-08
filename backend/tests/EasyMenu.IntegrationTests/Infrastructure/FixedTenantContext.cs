using EasyMenu.Application.Abstractions;
using EasyMenu.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EasyMenu.IntegrationTests.Infrastructure;

/// <summary>A fixed tenant for using <see cref="AppDbContext"/> outside an HTTP request (global query filters apply).</summary>
public sealed class FixedTenantContext(Guid? establishmentId, Guid? userId = null) : ITenantContext
{
    public Guid? UserId { get; } = userId;

    public Guid? EstablishmentId { get; } = establishmentId;

    /// <summary>An <see cref="AppDbContext"/> with the API's options (interceptors included) acting as <paramref name="establishmentId"/>.</summary>
    public static AppDbContext CreateDbContext(IServiceProvider services, Guid? establishmentId) =>
        new(services.GetRequiredService<DbContextOptions<AppDbContext>>(), new FixedTenantContext(establishmentId));
}
