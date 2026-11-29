using System.ComponentModel.DataAnnotations;

namespace BibliotecaApi.Models;

public class Libro
{
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string Titulo { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string Autor { get; set; } = string.Empty;

    // Cantidad de ejemplares disponibles para prestar.
    [Range(0, int.MaxValue)]
    public int Stock { get; set; }
}
