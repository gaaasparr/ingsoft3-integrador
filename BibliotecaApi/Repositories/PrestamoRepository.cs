using BibliotecaApi.Data;
using BibliotecaApi.Models;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaApi.Repositories;

public class PrestamoRepository : IPrestamoRepository
{
    private readonly BibliotecaContext _context;

    public PrestamoRepository(BibliotecaContext context)
    {
        _context = context;
    }

    // Include(Libro) para que el front pueda mostrar el título sin otra llamada.
    public Task<List<Prestamo>> GetAllAsync() =>
        _context.Prestamos
            .Include(p => p.Libro)
            .OrderByDescending(p => p.FechaPrestamo)
            .ToListAsync();

    public Task<Prestamo?> GetByIdAsync(int id) =>
        _context.Prestamos.Include(p => p.Libro).FirstOrDefaultAsync(p => p.Id == id);

    public Task<int> CountActivosBySocioAsync(string socio) =>
        _context.Prestamos.CountAsync(p => p.Socio == socio && !p.Devuelto);

    public async Task<Prestamo> AddAsync(Prestamo prestamo)
    {
        _context.Prestamos.Add(prestamo);
        await _context.SaveChangesAsync();
        return prestamo;
    }

    public async Task UpdateAsync(Prestamo prestamo)
    {
        _context.Prestamos.Update(prestamo);
        await _context.SaveChangesAsync();
    }
}
