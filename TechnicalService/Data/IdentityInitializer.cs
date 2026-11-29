using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TechnicalService.Constants;
using TechnicalService.Models.Identity;

namespace TechnicalService.Data;

public static class IdentityInitializer
{
    public static async Task EnsureRolesAsync(RoleManager<IdentityRole> roleManager)
    {
        foreach (var roleName in RoleNames.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var result = await roleManager.CreateAsync(new IdentityRole(roleName));
                if (!result.Succeeded)
                {
                    var errors = string.Join("; ", result.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Failed to create role '{roleName}': {errors}");
                }
            }
        }
    }

    public static async Task<(ApplicationUser Admin, ApplicationUser Advisor, ApplicationUser Technician)>
        EnsureRolesAndDevUsersAsync(IServiceProvider serviceProvider)
    {
        var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var configuration = serviceProvider.GetRequiredService<IConfiguration>();
        var environment = serviceProvider.GetRequiredService<IHostEnvironment>();

        await EnsureRolesAsync(roleManager);

        var configuredPassword = configuration["Seed:DefaultPassword"];
        var defaultPassword = !string.IsNullOrWhiteSpace(configuredPassword)
            ? configuredPassword
            : environment.IsDevelopment()
                ? "DevPass123!"
                : throw new InvalidOperationException(
                    "Development dışındaki ortamlarda Seed:DefaultPassword yapılandırılmalıdır.");

        var admin = await EnsureDevUserAsync(
            userManager,
            "admin@technicalservice.local",
            "Barış",
            "Yönetici",
            RoleNames.Admin,
            defaultPassword);

        var advisor = await EnsureDevUserAsync(
            userManager,
            "danisman@technicalservice.local",
            "Ayşe",
            "Danışman",
            RoleNames.Advisor,
            defaultPassword);

        var technician = await EnsureDevUserAsync(
            userManager,
            "teknisyen@technicalservice.local",
            "Mehmet",
            "Teknisyen",
            RoleNames.Technician,
            defaultPassword);

        return (admin, advisor, technician);
    }

    private static async Task<ApplicationUser> EnsureDevUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string firstName,
        string lastName,
        string roleName,
        string password)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FirstName = firstName,
                LastName = lastName,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                var errors = string.Join("; ", createResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to create seed user '{email}': {errors}");
            }
        }
        else
        {
            var needsUpdate = false;
            if (!user.EmailConfirmed)
            {
                user.EmailConfirmed = true;
                needsUpdate = true;
            }

            if (needsUpdate)
            {
                var updateResult = await userManager.UpdateAsync(user);
                if (!updateResult.Succeeded)
                {
                    var errors = string.Join("; ", updateResult.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Failed to update seed user '{email}': {errors}");
                }
            }
        }

        if (string.IsNullOrWhiteSpace(user.SecurityStamp))
        {
            var stampResult = await userManager.UpdateSecurityStampAsync(user);
            if (!stampResult.Succeeded)
            {
                var errors = string.Join("; ", stampResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to update security stamp for '{email}': {errors}");
            }
        }

        var existingRoles = await userManager.GetRolesAsync(user);
        if (existingRoles.Count == 0)
        {
            var roleResult = await userManager.AddToRoleAsync(user, roleName);
            if (!roleResult.Succeeded)
            {
                var errors = string.Join("; ", roleResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to assign role '{roleName}' to '{email}': {errors}");
            }
        }

        return user;
    }
}
