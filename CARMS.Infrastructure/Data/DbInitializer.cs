using CARMS.Core.Entities.MasterData;
using CARMS.Core.SeedData;
using CARMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CARMS.Infrastructure.Data;

/// <summary>
/// Phase 0 boot sequence: apply migrations, seed master data + roles, create the default admin.
/// Safe to run on every start — everything is guarded by emptiness/existence checks.
/// </summary>
public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        var config = services.GetRequiredService<IConfiguration>();
        var context = services.GetRequiredService<CARMSDbContext>();
        await context.Database.MigrateAsync();

        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();

        foreach (var role in DefaultMasterData.Roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        await SeedIfEmptyAsync(context.Barangays,
            DefaultMasterData.Barangays.Select(n => new Barangay { Name = n }));
        await SeedIfEmptyAsync(context.ResidenceLgus,
            DefaultMasterData.ResidenceLgus.Select(x => new ResidenceLgu { Name = x.Name, IsLocal = x.IsLocal }));
        await SeedIfEmptyAsync(context.AgeBrackets,
            DefaultMasterData.AgeBrackets.Select(x => new AgeBracket { Label = x.Label, SortOrder = x.SortOrder, IsLocked = true }));
        await SeedIfEmptyAsync(context.Dispositions,
            DefaultMasterData.Dispositions.Select(l => new Disposition { Label = l }));
        await SeedIfEmptyAsync(context.ServiceTypes,
            DefaultMasterData.ServiceTypes.Select(l => new ServiceType { Label = l }));
        await SeedIfEmptyAsync(context.ApprehendingUnits,
            DefaultMasterData.ApprehendingUnits.Select(l => new ApprehendingUnit { Label = l }));

        await context.SaveChangesAsync();

        if (await userManager.FindByEmailAsync(DefaultMasterData.DefaultAdminEmail) is null)
        {
            // Prefer the Seed:AdminPassword user-secret; fall back to the constant.
            var password = config["Seed:AdminPassword"];
            if (string.IsNullOrWhiteSpace(password))
                password = DefaultMasterData.DefaultAdminPassword;

            var admin = new ApplicationUser
            {
                UserName = DefaultMasterData.DefaultAdminEmail,
                Email = DefaultMasterData.DefaultAdminEmail,
                DisplayName = "CARMS Admin",
                EmailConfirmed = true
            };

            var result = await userManager.CreateAsync(admin, password);
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(admin, "Admin");
            }
            else
            {
                // Never fail silently — a rejected seed password must be visible.
                var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");
                logger.LogError(
                    "Failed to seed the default admin ({Email}): {Errors}",
                    DefaultMasterData.DefaultAdminEmail,
                    string.Join("; ", result.Errors.Select(e => e.Description)));
            }
        }
    }

    private static async Task SeedIfEmptyAsync<TEntity>(DbSet<TEntity> set, IEnumerable<TEntity> seed)
        where TEntity : class
    {
        if (!await set.AnyAsync())
            set.AddRange(seed);
    }
}
