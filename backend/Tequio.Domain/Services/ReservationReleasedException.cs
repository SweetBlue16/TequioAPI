namespace Tequio.Domain.Services;

/// <summary>Signals that a cancelled payment has released the reserved packages.</summary>
public sealed class ReservationReleasedException() : Exception("El pago fue rechazado y los paquetes quedaron disponibles.");
