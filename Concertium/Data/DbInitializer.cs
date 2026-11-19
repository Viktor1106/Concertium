using Concertium.Data;
using Microsoft.AspNetCore.Identity;

namespace Concertium.Data
{
    public static class DbInitializer
    {
        public static async Task SeedRolesAndUsersAsync(IServiceProvider serviceProvider)
        {
            var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();

            // 1. Create roles if they don't exist yet
            string[] roleNames = { "Admin", "Moderator", "Artist", "Listener" };

            foreach (var roleName in roleNames)
            {
                if (!await roleManager.RoleExistsAsync(roleName))
                {
                    await roleManager.CreateAsync(new IdentityRole(roleName));
                }
            }

            // 2. Seed default Admin account
            await CreateUserWithRoleAsync(userManager, "admin@concertium.local", "Admin123", "Admin");

            // 3. Seed default Moderator account
            await CreateUserWithRoleAsync(userManager, "moderator@concertium.local", "Moderator123", "Moderator");

            // 4. Seed a regular Listener account for testing
            await CreateUserWithRoleAsync(userManager, "listener@concertium.local", "Listener123", "Listener");
        }

        private static async Task CreateUserWithRoleAsync(
            UserManager<ApplicationUser> userManager,
            string email,
            string password,
            string role)
        {
            var existingUser = await userManager.FindByEmailAsync(email);
            if (existingUser == null)
            {
                var user = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true
                };

                var result = await userManager.CreateAsync(user, password);
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(user, role);
                }
            }
        }
    }
}