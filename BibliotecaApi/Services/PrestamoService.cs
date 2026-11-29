using BibliotecaApi.Models;
using BibliotecaApi.Repositories;

namespace BibliotecaApi.Services;

// Acá viven TODAS las reglas de negocio de préstamos.
// Depende solo de interfaces de repositorio, así que en los tests se le pasan
// mocks y se prueba la lógica sin base de datos.
public class PrestamoService : IPrestamoService
{
    public const int MaxPrestamosActivos = 3;
    public const int DiasDePrestamo = 14;

    private readonly ILibroRepository _libros;
    private readonly IPrestamoRepository _prestamos;

    public PrestamoService(ILibroRepository libros, IPrestamoRepository prestamos)
    {
        _libros = libros;
        _prestamos = prestamos;
    }

    public Task<List<Prestamo>> ListarAsync() => _prestamos.GetAllAsync();

    public async Task<Prestamo> PrestarAsync(int libroId, string socio)
    {
        if (string.IsNullOrWhiteSpace(socio))
            throw new ReglaNegocioException("El socio es obligatorio.");

        socio = socio.Trim();

        var libro = await _libros.GetByIdAsync(libroId)
            ?? throw new KeyNotFoundException($"No existe el libro {libroId}.");

        // Regla 1: no se presta un libro sin stock.
        if (libro.Stock <= 0)
            throw new ReglaNegocioException($"El libro '{libro.Titulo}' no tiene stock.");

        // Regla 2: un socio no puede tener más de 3 préstamos activos.
        // Si ya tiene 3, este sería el cuarto -> se rechaza.
        var activos = await _prestamos.CountActivosBySocioAsync(socio);
        if (activos >= MaxPrestamosActivos)
            throw new ReglaNegocioException(
                $"El socio '{socio}' ya tiene {MaxPrestamosActivos} préstamos activos.");

        // Regla 3: la devolución es a los 14 días del préstamo.
        var ahora = DateTime.UtcNow;
        var prestamo = new Prestamo
        {
            LibroId = libro.Id,
            Socio = socio,
            FechaPrestamo = ahora,
            FechaDevolucion = ahora.AddDays(DiasDePrestamo),
            Devuelto = false
        };

        // Regla 4: al prestar baja el stock.
        libro.Stock--;
        await _libros.UpdateAsync(libro);

        return await _prestamos.AddAsync(prestamo);
    }

    public async Task<Prestamo> DevolverAsync(int prestamoId)
    {
        var prestamo = await _prestamos.GetByIdAsync(prestamoId)
            ?? throw new KeyNotFoundException($"No existe el préstamo {prestamoId}.");

        // Si ya se devolvió, devolverlo de nuevo sumaría stock de más.
        if (prestamo.Devuelto)
            throw new ReglaNegocioException("El préstamo ya fue devuelto.");

        var libro = await _libros.GetByIdAsync(prestamo.LibroId)
            ?? throw new KeyNotFoundException($"No existe el libro {prestamo.LibroId}.");

        // Regla 4: al devolver sube el stock.
        prestamo.Devuelto = true;
        libro.Stock++;

        await _libros.UpdateAsync(libro);
        await _prestamos.UpdateAsync(prestamo);

        return prestamo;
    }
}
