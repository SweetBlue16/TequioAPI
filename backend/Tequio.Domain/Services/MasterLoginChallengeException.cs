namespace Tequio.Domain.Services;

/// <summary>Signals that verified master credentials require a second factor before token issuance.</summary>
public sealed class MasterLoginChallengeException(Guid challengeId) : Exception("Ingresa el código enviado a tu correo.")
{
    /// <summary>Opaque reference bound to the newly issued login code.</summary>
    public Guid ChallengeId { get; } = challengeId;
}
