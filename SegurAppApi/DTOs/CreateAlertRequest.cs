using System.ComponentModel.DataAnnotations;

namespace SegurAppApi.DTOs;

public class CreateAlertRequest
{
    /// <summary>
    /// Palabra clave pronunciada o detectada; debe coincidir con una keyword configurada (sin distinguir mayusculas).
    /// </summary>
    /// <example>Emergencia</example>
    [Required]
    [StringLength(100, MinimumLength = 1)]
    public required string Word { get; init; }

    /// <summary>
    /// Latitud actual del usuario al momento de la alerta.
    /// </summary>
    /// <example>-34.6151</example>
    [Range(-90, 90)]
    public double UserLat { get; init; }

    /// <summary>
    /// Longitud actual del usuario al momento de la alerta.
    /// </summary>
    /// <example>-58.4333</example>
    [Range(-180, 180)]
    public double UserLng { get; init; }

    /// <summary>
    /// Si es true, la alerta se registra sin disparar sonido ni vibración en el dispositivo del usuario.
    /// </summary>
    /// <example>false</example>
    public bool IsSilent { get; init; } = false;

    /// <summary>
    /// Identificador único generado por el cliente (UUID) para garantizar idempotencia en reintentos offline.
    /// </summary>
    /// <example>550e8400-e29b-41d4-a716-446655440000</example>
    [StringLength(64)]
    public string? ClientAlertId { get; init; }
}
