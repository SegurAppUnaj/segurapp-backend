using System.ComponentModel.DataAnnotations;

namespace SegurAppApi.DTOs;

public class CreateContactRequest
{
    /// <summary>
    /// Nombre del contacto de emergencia.
    /// </summary>
    /// <example>Maria Gomez</example>
    [Required]
    public required string Name { get; init; }

    /// <summary>
    /// Telefono del contacto de emergencia.
    /// </summary>
    /// <example>+5491166677788</example>
    [Required]
    public required string Phone { get; init; }

    /// <summary>
    /// Latitud de la ubicacion habitual del contacto.
    /// </summary>
    /// <example>-34.6037</example>
    [Range(-90, 90)]
    public double Lat { get; init; }

    /// <summary>
    /// Longitud de la ubicacion habitual del contacto.
    /// </summary>
    /// <example>-58.3816</example>
    [Range(-180, 180)]
    public double Lng { get; init; }
}
