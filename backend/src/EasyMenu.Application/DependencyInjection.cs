using EasyMenu.Application.Auth;
using EasyMenu.Application.Common;
using EasyMenu.Application.Establishments;
using EasyMenu.Application.Abstractions;
using EasyMenu.Application.Menu;
using EasyMenu.Application.Orders;
using EasyMenu.Application.Reservations;
using EasyMenu.Application.Staff;
using Microsoft.Extensions.DependencyInjection;

namespace EasyMenu.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<AuthService>();
        services.AddScoped<EstablishmentService>();
        services.AddScoped<CategoryService>();
        services.AddScoped<MenuItemService>();
        services.AddScoped<PublicMenuService>();
        services.AddScoped<StaffService>();
        services.AddScoped<OrderQueryService>();
        services.AddScoped<CheckoutService>();
        services.AddScoped<KitchenService>();
        services.AddScoped<SpaceService>();
        services.AddScoped<ReservationAdminService>();
        services.AddScoped<PublicSpaceService>();
        services.AddScoped<ReservationService>();
        services.AddSingleton<IReservationCodeGenerator, RandomReservationCodeGenerator>();
        services.AddSingleton<IPickupCodeGenerator, RandomPickupCodeGenerator>();

        // Bound to the Reservations section by the host (Program.cs); defaults: America/Sao_Paulo, 60 days.
        services.AddOptions<ReservationOptions>()
            .Validate(o => o.MaxDaysAhead >= 0, "Reservations:MaxDaysAhead must not be negative.");
        services.AddSingleton<IBusinessCalendar, BusinessCalendar>();
        return services;
    }
}
