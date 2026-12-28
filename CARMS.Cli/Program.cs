using CARMS.Core.SeedData;
using CARMS.Infrastructure.Data;
using CARMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

// ─────────────────────────────────────────────────────────────────────────────
// CARMS database CLI  ·  run via the `carms` wrapper:
//
//   carms db migrate        apply pending migrations
//   carms db seed           seed master data + roles + default admin (idempotent)
//   carms db reset [--yes]  DROP + migrate + seed (destructive!)
//   carms db drop  [--yes]  drop the database (destructive!)
//   carms db admin <email> <password> [displayName] [--role <role>]
//
// Reads the same connection-string user-secret as CARMS.Api (shared secret id).
// ─────────────────────────────────────────────────────────────────────────────

const string usage = """
CARMS database CLI

Usage (via the `carms` wrapper):
  carms db migrate                        apply pending migrations
  carms db seed                           seed master data + roles + admin (idempotent)
  carms db reset [--yes]                  DROP the database, re-migrate, re-seed (destructive)
  carms db drop  [--yes]                  DROP the database (destructive)
  carms db admin <email> <password> [name] [--role <role>]
                                          create a staff account (default role: Admin)

Options:
  --yes                                   skip the confirmation prompt on destructive commands
""";

if (args.Length == 0 || args[0].ToLowerInvariant() != "db")
{
    Console.WriteLine(args.Length > 0 ? $"Unknown command '{args[0]}'." : "No command given.");
    Console.WriteLine(usage);
    return 1;
}

var rest = args.Skip(1).ToArray();
var command = rest.FirstOrDefault()?.ToLowerInvariant();
var yes = rest.Any(a => a.Equals("--yes", StringComparison.OrdinalIgnoreCase));
var positional = rest.Skip(1).Where(a => !a.StartsWith("--")).ToArray();

var config = new ConfigurationBuilder()
    .AddUserSecrets<Program>()
    .Build();

var connectionString = config.GetConnectionString("Default");
if (string.IsNullOrEmpty(connectionString))
{
    Console.WriteLine("No ConnectionStrings:Default in user-secrets. Set it on the CARMS.Api project (shared secret id).");
    return 1;
}

var services = new ServiceCollection();
services.AddSingleton<IConfiguration>(config);
services.AddLogging(b =>
{
    b.AddSimpleConsole(o =>
    {
        o.SingleLine = true;
        o.TimestampFormat = "HH:mm:ss ";
    });
    b.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
    b.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
});
services.AddDbContext<CARMSDbContext>(o => o.UseNpgsql(connectionString));
services
    .AddIdentityCore<ApplicationUser>()
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<CARMSDbContext>();

await using var sp = services.BuildServiceProvider();

return command switch
{
    "migrate" => await MigrateAsync(sp),
    "seed" => await SeedAsync(sp),
    "reset" => await ResetAsync(sp, yes),
    "drop" => await DropAsync(sp, yes),
    "admin" => await CreateAdminAsync(sp, positional, rest),
    _ => Unknown(command),
};

static int Unknown(string? command)
{
    Console.WriteLine($"Unknown db command '{command}'.");
    Console.WriteLine(usage);
    return 1;
}

static async Task<int> MigrateAsync(IServiceProvider sp)
{
    var db = sp.GetRequiredService<CARMSDbContext>();
    Console.WriteLine("Applying migrations…");
    await db.Database.MigrateAsync();
    Console.WriteLine("✓ Database is up to date.");
    return 0;
}

static async Task<int> SeedAsync(IServiceProvider sp)
{
    Console.WriteLine("Seeding (existing data is skipped)…");
    await DbInitializer.InitializeAsync(sp);
    Console.WriteLine("✓ Seeded.");
    return 0;
}

static async Task<int> ResetAsync(IServiceProvider sp, bool yes)
{
    if (!await ConfirmDropAsync(yes)) return 1;
    var db = sp.GetRequiredService<CARMSDbContext>();
    Console.WriteLine("Dropping database…");
    await db.Database.EnsureDeletedAsync();
    Console.WriteLine("Applying migrations…");
    await db.Database.MigrateAsync();
    Console.WriteLine("Seeding…");
    await DbInitializer.InitializeAsync(sp);
    Console.WriteLine("✓ Database reset complete.");
    Console.WriteLine($"  Default admin: {DefaultMasterData.DefaultAdminEmail} / (Seed:AdminPassword secret or {DefaultMasterData.DefaultAdminPassword})");
    return 0;
}

static async Task<int> DropAsync(IServiceProvider sp, bool yes)
{
    if (!await ConfirmDropAsync(yes)) return 1;
    var db = sp.GetRequiredService<CARMSDbContext>();
    Console.WriteLine("Dropping database…");
    await db.Database.EnsureDeletedAsync();
    Console.WriteLine("✓ Database dropped.");
    return 0;
}

static async Task<bool> ConfirmDropAsync(bool yes)
{
    if (yes) return true;
    Console.Write("This DROPS the entire carms database (all records lost). Type YES to continue: ");
    var answer = Console.ReadLine();
    if (answer?.Trim().Equals("YES", StringComparison.OrdinalIgnoreCase) == true) return true;
    Console.WriteLine("Aborted.");
    return false;
}

static async Task<int> CreateAdminAsync(IServiceProvider sp, string[] positional, string[] allArgs)
{
    if (positional.Length < 2)
    {
        Console.WriteLine("Usage: carms db admin <email> <password> [displayName] [--role <role>]");
        return 1;
    }

    var email = positional[0].Trim();
    var password = positional[1];
    var displayName = positional.Length > 2 ? positional[2] : email.Split('@')[0];
    var role = "Admin";
    var roleFlag = allArgs.Select(a => a.ToLowerInvariant()).ToList();
    var roleIndex = roleFlag.IndexOf("--role");
    if (roleIndex >= 0 && roleIndex + 1 < allArgs.Length)
        role = allArgs[roleIndex + 1];

    var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
    var roleManager = sp.GetRequiredService<RoleManager<IdentityRole>>();

    if (await userManager.FindByEmailAsync(email) is not null)
    {
        Console.WriteLine($"✗ A user with email {email} already exists.");
        return 1;
    }

    if (!await roleManager.RoleExistsAsync(role))
        await roleManager.CreateAsync(new IdentityRole(role));

    var user = new ApplicationUser
    {
        UserName = email,
        Email = email,
        DisplayName = displayName,
        EmailConfirmed = true
    };

    var result = await userManager.CreateAsync(user, password);
    if (!result.Succeeded)
    {
        Console.WriteLine("✗ Could not create the user:");
        foreach (var err in result.Errors)
            Console.WriteLine($"   - {err.Description}");
        return 1;
    }

    await userManager.AddToRoleAsync(user, role);
    Console.WriteLine($"✓ Created {email} with role {role}.");
    return 0;
}

// ref: CARMS.Core.SeedData
