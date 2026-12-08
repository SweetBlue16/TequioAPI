using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Tequio.Domain.Dtos;
using Tequio.Domain.Email;
using Tequio.Infrastructure.Models;

namespace Tequio.Api.Workers;

/// <summary>Claims one durable email and records delivery, expiry or bounded backoff.</summary>
public sealed class EmailDispatcher(TequioDbContext database, IDataProtectionProvider protection,
    [FromKeyedServices("smtp")] IEmailService transport, ILogger<EmailDispatcher> logger)
{
    private sealed record Job(long Id, string Payload, int? CodeId, int Attempts);

    /// <summary>Processes the next eligible job, returning false when the queue is idle.</summary>
    public async Task<bool> DispatchAsync(CancellationToken cancellationToken)
    {
        Guid claim = Guid.NewGuid();
        await database.Database.ExecuteSqlRawAsync("""
            UPDATE dbo.EmailOutbox SET State='Failed', Claim=NULL
            WHERE State='Sending' AND AvailableAt<=SYSUTCDATETIME() AND Attempts>=5
            """, cancellationToken);
        var claimed = await database.Database.SqlQuery<Job>($"""
            ;WITH nextJob AS (
                SELECT TOP (1) * FROM dbo.EmailOutbox WITH (UPDLOCK,READPAST,ROWLOCK)
                WHERE State IN ('Pending','Sending') AND AvailableAt<=SYSUTCDATETIME() AND Attempts<5
                ORDER BY AvailableAt, Id
            )
            UPDATE nextJob SET State='Sending', Claim={claim}, Attempts=Attempts+1,
                AvailableAt=DATEADD(MINUTE,2,SYSUTCDATETIME())
            OUTPUT inserted.Id, inserted.Payload, inserted.CodeId, inserted.Attempts
            """).ToListAsync(cancellationToken);
        if (claimed.Count == 0)
        {
            return false;
        }

        var job = claimed[0];
        string state = "Delivered";
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            string json = protection.CreateProtector(EmailOutbox.ProtectionPurpose).Unprotect(job.Payload);
            if (job.CodeId.HasValue)
            {
                bool current = await database.Database.SqlQuery<int>($"""
                    SELECT COUNT(*) AS Value
                    FROM dbo.VerificationCode AS code
                    JOIN dbo.EmailOutbox AS job ON job.CodeId=code.Id
                    WHERE code.Id={job.CodeId} AND code.RemainingAttempts>0 AND code.ExpirationDate>GETDATE()
                        AND job.Id={job.Id} AND job.State='Sending' AND job.Claim={claim}
                    """).SingleAsync(cancellationToken) == 1;
                if (current)
                {
                    await transport.SendSecurityCodeAsync(JsonSerializer.Deserialize<SecurityCodeEmailRequest>(json)!, timeout.Token);
                }
                else
                {
                    state = "Expired";
                }
            }
            else
            {
                await transport.SendOrderReceiptEmailAsync(JsonSerializer.Deserialize<OrderReceiptEmailDto>(json)!, timeout.Token);
            }
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            state = job.Attempts >= 5 ? "Failed" : "Pending";
            logger.LogWarning("Falló el envío de la notificación {JobId}, intento {Attempt}.", job.Id, job.Attempts);
        }
        int delaySeconds = 15 << (job.Attempts - 1);
        await database.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE dbo.EmailOutbox SET State={state}, Claim=NULL,
                AvailableAt=DATEADD(SECOND,{delaySeconds},SYSUTCDATETIME()),
                Payload=CASE WHEN {state} IN ('Delivered','Expired') THEN NULL ELSE Payload END
            WHERE Id={job.Id} AND Claim={claim}
            """, cancellationToken);
        return true;
    }
}
