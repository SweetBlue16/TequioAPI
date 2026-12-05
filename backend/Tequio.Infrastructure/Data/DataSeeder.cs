using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Tequio.Domain.Constants;
using Tequio.Infrastructure.Models;

namespace Tequio.Infrastructure.Data
{
    /// <summary>
    /// Seeds initial required data into the database securely without hardcoding credentials.
    /// </summary>
    public class DataSeeder
    {
        private readonly TequioDbContext _dbContext;
        private readonly IConfiguration _configuration;

        /// <summary>
        /// Initializes a new instance of the <see cref="DataSeeder"/> class.
        /// </summary>
        /// <param name="dbContext">Application database context.</param>
        /// <param name="configuration">Application configuration provider.</param>
        public DataSeeder(TequioDbContext dbContext, IConfiguration configuration)
        {
            _dbContext = dbContext;
            _configuration = configuration;
        }

        /// <summary>
        /// Ensures the master administrator account exists in the database using configured credentials.
        /// </summary>
        public virtual async Task SeedAdminAsync()
        {
            string email = _configuration["MasterAdmin:Email"] ?? string.Empty;
            string password = _configuration["MasterAdmin:Password"] ?? string.Empty;

            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            {
                throw new InvalidOperationException(ErrorMessages.MasterAdminCredentialsNotConfigured);
            }

            bool adminExists = await _dbContext.Users.AnyAsync(u => u.Email == email);

            if (!adminExists)
            {
                string passwordHash = BCrypt.Net.BCrypt.HashPassword(password);
                await _dbContext.Database.ExecuteSqlRawAsync(
                    @"INSERT INTO [dbo].[User]
                      ([RoleId], [Email], [PasswordHash], [FirstName], [PaternalLastName],
                       [BirthDate], [IsVerified], [RegistrationDate])
                      VALUES
                      (4, @email, @hash, 'Admin', 'Maestro', '2000-01-01', 1, GETUTCDATE())",
                    new SqlParameter("@email", email),
                    new SqlParameter("@hash", passwordHash));
            }
        }
    }
}