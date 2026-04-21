using System.ComponentModel.DataAnnotations;

namespace SegurAppApi.DTOs;

public class CreateKeywordRequest
{
    /// <summary>
    /// Palabra clave personalizada para activar una alerta (cualquier texto corto, por ejemplo Ayuda, Auxilio o Emergencia).
    /// </summary>
    /// <example>Ayuda</example>
    [Required]
    [StringLength(100, MinimumLength = 1)]
    public required string Word { get; init; }

    /// <summary>
    /// Identificador del contacto asociado a la keyword.
    /// </summary>
    /// <example>12</example>
    [Range(1, int.MaxValue)]
    public int ContactId { get; init; }
}
