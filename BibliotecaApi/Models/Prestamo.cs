namespace BibliotecaApi.Models;

public class Prestamo
{
    public int Id { get; set; }

    public int LibroId { get; set; }

    // Navegación: permite devolver el título del libro al listar préstamos.
    public Libro? Libro { get; set; }

    public string Socio { get; set; } = string.Empty;

    public DateTime FechaPrestamo { get; set; }

    // Siempre FechaPrestamo + 14 días (lo calcula PrestamoService).
    public DateTime FechaDevolucion { get; set; }

    public bool Devuelto { get; set; }
}
