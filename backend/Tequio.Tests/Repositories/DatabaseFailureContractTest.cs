using Microsoft.Data.SqlClient;
using Tequio.Domain.Constants;
using Tequio.Domain.Services;
using Tequio.Infrastructure.Helpers;
using Tequio.Tests.Http;
using Xunit;

namespace Tequio.Tests.Repositories;

/// <summary>Checks translation of SQL Server business errors independently of procedure validation order.</summary>
[Collection("DatabaseCollection")]
public class DatabaseFailureContractTest(DatabaseFixture fixture)
{
    private async Task<SqlException> RaiseAsync(int number)
    {
        await using var connection = new SqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "THROW @number, 'private database diagnostic', 1;";
        command.Parameters.Add("@number", System.Data.SqlDbType.Int).Value = number;
        return await Assert.ThrowsAsync<SqlException>(() => command.ExecuteNonQueryAsync());
    }

    [Theory]
    [InlineData(50021, typeof(VerificationCodeRateLimitException))]
    [InlineData(50022, typeof(VerificationCodeRateLimitException))]
    [InlineData(50023, typeof(ArgumentException))]
    [InlineData(50024, typeof(ArgumentException))]
    [InlineData(50101, typeof(ArgumentException))]
    [InlineData(50103, typeof(InvalidOperationException))]
    [InlineData(50104, typeof(KeyNotFoundException))]
    [InlineData(50105, typeof(ArgumentException))]
    [InlineData(50204, typeof(ArgumentException))]
    [InlineData(50205, typeof(UnauthorizedAccessException))]
    [InlineData(50206, typeof(InvalidOperationException))]
    [InlineData(50207, typeof(InvalidOperationException))]
    [InlineData(50208, typeof(InvalidOperationException))]
    [InlineData(50301, typeof(ArgumentException))]
    [InlineData(50302, typeof(KeyNotFoundException))]
    [InlineData(50304, typeof(ArgumentException))]
    [InlineData(50306, typeof(ArgumentException))]
    [InlineData(50307, typeof(KeyNotFoundException))]
    [InlineData(50309, typeof(OrderConflictException))]
    [InlineData(50310, typeof(ArgumentException))]
    [InlineData(50314, typeof(OrderConflictException))]
    [InlineData(50315, typeof(ArgumentException))]
    public async Task TestMapWithProcedureFailureShouldPreserveCategoryAndHideDiagnostics(int number, Type category)
    {
        var error = await RaiseAsync(number);

        var translated = SqlExceptionMapper.Map(error);

        Assert.Equal(number, error.Number);
        Assert.IsType(category, translated);
        Assert.DoesNotContain("private database diagnostic", translated.Message);
    }

    [Fact]
    public async Task TestRespondWithUnexpectedDatabaseFailureShouldReturnGenericError()
    {
        var error = await RaiseAsync(59999);
        Assert.Equal(ErrorMessages.DatabaseError, SqlExceptionMapper.Map(error).Message);
        await FailureResponseTest.AssertResponseAsync(error, 500, ErrorMessages.DatabaseError);
    }
}
