using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Tequio.Domain.Dtos;
using Tequio.Domain.Email;
using Tequio.Infrastructure.Models;

namespace Tequio.Api.Workers;

/// <summary>Persists encrypted email jobs. SMTP is handled by a separate worker.</summary>
public sealed class EmailOutbox(TequioDbContext database, IDataProtectionProvider protection) : IEmailService
{
    internal const string ProtectionPurpose = "Tequio.EmailOutbox.v1";
    private readonly IDataProtector _protector = protection.CreateProtector(ProtectionPurpose);

    /// <inheritdoc />
    public async Task SendSecurityCodeAsync(SecurityCodeEmailRequest request, CancellationToken cancellationToken = default)
    {
        string payload = _protector.Protect(JsonSerializer.Serialize(request));
        string purpose = request.Type.ToString();
        int inserted = await database.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT dbo.EmailOutbox(JobKey, Payload, CodeId)
            SELECT TOP (1) CONCAT(N'otp-',Id), {payload}, Id FROM dbo.VerificationCode
            WHERE UserId={request.UserId} AND Type={purpose} AND Code={request.VerificationCode}
                AND RemainingAttempts>0 AND ExpirationDate>GETDATE()
            ORDER BY Id DESC
            """, cancellationToken);
        if (inserted != 1)
        {
            throw new InvalidOperationException("El código ya no está disponible para su envío.");
        }
    }

    /// <inheritdoc />
    public async Task SendOrderReceiptEmailAsync(OrderReceiptEmailDto receipt, CancellationToken cancellationToken = default)
    {
        string key = "receipt-" + receipt.OrderFolio;
        string payload = _protector.Protect(JsonSerializer.Serialize(receipt));
        await database.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT dbo.EmailOutbox(JobKey, Payload)
            SELECT {key}, {payload} WHERE NOT EXISTS (
                SELECT 1 FROM dbo.EmailOutbox WITH (UPDLOCK,HOLDLOCK) WHERE JobKey={key}
            )
            """, cancellationToken);
    }
}
