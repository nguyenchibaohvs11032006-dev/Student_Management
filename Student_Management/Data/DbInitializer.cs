using Microsoft.AspNetCore.Identity;
using System.Security.Claims;

namespace Student_Management.Data
{
    public static class DbInitializer
    {
        public static async Task SeedRolesAndAdminAsync(IServiceProvider serviceProvider)
        {
            using var scope = serviceProvider.CreateScope();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

            string[] roles = { "Admin", "Lecturer", "Student" };

            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            await EnsureAdminAsync(userManager);
        }

        private static async Task EnsureAdminAsync(
            UserManager<IdentityUser> userManager,
            string email = "admin@student.edu.vn",
            string password = "Admin@123")
        {
            var user = await userManager.FindByEmailAsync(email);
            if (user == null)
            {
                user = new IdentityUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true
                };

                var result = await userManager.CreateAsync(user, password);
                if (!result.Succeeded)
                {
                    return;
                }
            }

            if (!await userManager.IsInRoleAsync(user, "Admin"))
            {
                await userManager.AddToRoleAsync(user, "Admin");
            }

            var claims = await userManager.GetClaimsAsync(user);
            if (!claims.Any(claim => claim.Type == "DisplayName"))
            {
                await userManager.AddClaimAsync(user, new Claim("DisplayName", "System Admin"));
            }
        }
    }
}