
using BulkyBookDataAccess.Data;
using BulkyBookModels;
using BulkyBookUtility;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace BulkyBookDataAccess.DbInitializer
{
    public class DbInitializer : IDbInitializer
    {
        private readonly ApplicationDBContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly IConfiguration _configuration;

        public DbInitializer(
            ApplicationDBContext db,
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            IConfiguration configuration)
        {
            _db = db;
            _userManager = userManager;
            _roleManager = roleManager;
            _configuration = configuration;
        }

        public async Task InitializeAsync()
        {
            // Apply pending PostgreSQL migrations
            var pendingMigrations =
                await _db.Database.GetPendingMigrationsAsync();

            if (pendingMigrations.Any())
            {
                await _db.Database.MigrateAsync();
            }

            // Create roles independently
            string[] roles =
            {
                SD.RoleCustomer,
                SD.RoleAdmin,
                SD.RoleEmployee
            };

            foreach (var role in roles)
            {
                if (!await _roleManager.RoleExistsAsync(role))
                {
                    var roleResult =
                        await _roleManager.CreateAsync(
                            new IdentityRole(role));

                    if (!roleResult.Succeeded)
                    {
                        throw new Exception(
                            $"Failed to create role {role}: " +
                            string.Join(", ",
                                roleResult.Errors.Select(e => e.Description)));
                    }
                }
            }

            // Seed Admin user
            var adminEmail =
                _configuration["AdminSeed:Email"];

            var adminPassword =
                _configuration["AdminSeed:Password"];

            if (string.IsNullOrWhiteSpace(adminEmail) ||
                string.IsNullOrWhiteSpace(adminPassword))
            {
                throw new InvalidOperationException(
                    "AdminSeed configuration is missing.");
            }

            var user = await _userManager
                .FindByEmailAsync(adminEmail);

            if (user == null)
            {
                user = new ApplicationUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    EmailConfirmed = true,
                    Name = "Admin",
                    PhoneNumber = "0123456789",
                    StreetAddress = "Test 123",
                    State = "NY",
                    PostalCode = "12345",
                    City = "Manhattan"
                };

                var result = await _userManager
                    .CreateAsync(user, adminPassword);

                if (!result.Succeeded)
                {
                    throw new Exception(
                        "Failed to create Admin: " +
                        string.Join(", ",
                            result.Errors.Select(e => e.Description)));
                }
            }

            // Ensure Admin role is assigned
            if (!await _userManager.IsInRoleAsync(
                    user, SD.RoleAdmin))
            {
                var roleResult = await _userManager
                    .AddToRoleAsync(user, SD.RoleAdmin);

                if (!roleResult.Succeeded)
                {
                    throw new Exception(
                        "Failed to assign Admin role: " +
                        string.Join(", ",
                            roleResult.Errors.Select(e => e.Description)));
                }
            }
        }
    }
}
