using BibliotecaApi.Models;

namespace BibliotecaApi.Repositories;

public interface IPrestamoRepository
{
    Task<List<Prestamo>> GetAllAsync();
    Task<Prestamo?> GetByIdAsync(int id);

    // Préstamos no devueltos de un socio: lo usa la regla "máximo 3 activos".
    Task<int> CountActivosBySocioAsync(string socio);

    Task<Prestamo> AddAsync(Prestamo prestamo);
    Task UpdateAsync(Prestamo prestamo);
}
