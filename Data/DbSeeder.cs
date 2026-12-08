using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Webshop.Models;

namespace Webshop.Data;

public static class DbSeeder
{
    public const string AdminEmail = "admin@webshop.hu";
    public const string AdminPassword = "Admin123!";
    public const string CustomerEmail = "vasarlo@webshop.hu";
    public const string CustomerPassword = "Vasarlo123!";

    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;
        var db = provider.GetRequiredService<AppDbContext>();

        await PrepareDatabaseAsync(db);
        await SeedRolesAsync(provider.GetRequiredService<RoleManager<IdentityRole>>());

        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        await SeedUserAsync(userManager, AdminEmail, AdminPassword, "Admin Adminisztrátor", Roles.Admin);
        await SeedUserAsync(userManager, CustomerEmail, CustomerPassword, "Teszt Vásárló", Roles.Customer);

        await SeedCatalogAsync(db);
    }

    private static async Task PrepareDatabaseAsync(AppDbContext db)
    {
        if (!db.Database.IsRelational())
        {
            await db.Database.EnsureCreatedAsync();
            return;
        }

        if (!db.Database.GetMigrations().Any())
        {
            throw new InvalidOperationException(
                "Nincs még migráció. A Package Manager Console-ban futtasd: Add-Migration InitialCreate");
        }

        await db.Database.MigrateAsync();
    }

    private static async Task SeedRolesAsync(RoleManager<IdentityRole> roleManager)
    {
        foreach (var role in new[] { Roles.Admin, Roles.Customer })
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }
    }

    private static async Task SeedUserAsync(
        UserManager<ApplicationUser> userManager, string email, string password, string fullName, string role)
    {
        if (await userManager.FindByEmailAsync(email) is not null)
        {
            return;
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName
        };

        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            var errors = string.Join(" ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Nem sikerült létrehozni a(z) {email} felhasználót: {errors}");
        }

        await userManager.AddToRoleAsync(user, role);
    }

    private static async Task SeedCatalogAsync(AppDbContext db)
    {
        if (await db.Categories.AnyAsync())
        {
            return;
        }

        var electronics = new Category { Name = "Elektronika", Description = "Telefonok, fülhallgatók, kiegészítők" };
        var clothing = new Category { Name = "Ruházat", Description = "Pólók, pulóverek, kabátok" };
        var books = new Category { Name = "Könyvek", Description = "Szépirodalom és szakkönyvek" };
        var home = new Category { Name = "Otthon", Description = "Konyha és lakberendezés" };

        db.Categories.AddRange(electronics, clothing, books, home);
        db.Products.AddRange(
            NewProduct("Vezeték nélküli fülhallgató", "Bluetooth 5.3, zajszűrés, 30 óra üzemidő.", 24990, 25, electronics),
            NewProduct("USB-C töltő 65W", "Gyorstöltő laptophoz és telefonhoz.", 12990, 40, electronics),
            NewProduct("Okosóra", "Pulzusmérés, lépésszámláló, értesítések.", 45990, 10, electronics),
            NewProduct("Pamut póló", "100% pamut, több színben.", 4990, 100, clothing),
            NewProduct("Kapucnis pulóver", "Meleg, bolyhozott belsővel.", 13990, 30, clothing),
            NewProduct("C# programozás kezdőknek", "Lépésről lépésre a C# nyelv alapjaitól.", 8990, 15, books),
            NewProduct("Tiszta kód", "Útmutató az olvasható, karbantartható kódhoz.", 11990, 12, books),
            NewProduct("Kerámia bögre", "350 ml, mosogatógépben mosható.", 2990, 60, home),
            NewProduct("Asztali lámpa", "LED, állítható fényerő.", 9990, 20, home));

        await db.SaveChangesAsync();
    }

    private static Product NewProduct(string name, string description, decimal price, int stock, Category category) =>
        new()
        {
            Name = name,
            Description = description,
            Price = price,
            Stock = stock,
            Category = category
        };
}
