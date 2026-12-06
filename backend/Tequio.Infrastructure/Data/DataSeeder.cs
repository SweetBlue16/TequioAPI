using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Tequio.Domain.Constants;
using Tequio.Infrastructure.Models;

namespace Tequio.Infrastructure.Data
{
    /// <summary>
    /// Seeds initial required data into SQL Server at startup without hardcoding credentials in source code.
    /// </summary>
    public class DataSeeder
    {
        private readonly TequioDbContext _dbContext;
        private readonly IConfiguration _configuration;

        /// <summary>
        /// Initializes a new instance of the <see cref="DataSeeder"/> class.
        /// </summary>
        /// <param name="dbContext">Application database context.</param>
        /// <param name="configuration">
        /// Application configuration providing <c>MasterAdmin:Email</c> and <c>MasterAdmin:Password</c>.
        /// </param>
        public DataSeeder(TequioDbContext dbContext, IConfiguration configuration)
        {
            _dbContext = dbContext;
            _configuration = configuration;
        }

        /// <summary>
        /// Ensures the initial verified master administrator account (role ID 4) exists in SQL Server,
        /// creating it with a BCrypt password hash when absent.
        /// </summary>
        /// <returns>Task representing the asynchronous seeding operation.</returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when <c>MasterAdmin:Email</c> or <c>MasterAdmin:Password</c> is missing from configuration.
        /// </exception>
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