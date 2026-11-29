using BibliotecaApi.Data;
using BibliotecaApi.Models;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaApi.Repositories;

// Implementación real con EF Core. Solo lee y guarda: no tiene reglas de negocio.
public class LibroRepository : ILibroRepository
{
    private readonly BibliotecaContext _context;

    public LibroRepository(BibliotecaContext context)
    {
        _context = context;
    }

    public Task<List<Libro>> GetAllAsync() =>
        _context.Libros.OrderBy(l => l.Titulo).ToListAsync();

    public Task<Libro?> GetByIdAsync(int id) =>
        _context.Libros.FirstOrDefaultAsync(l => l.Id == id);

    public async Task<Libro> AddAsync(Libro libro)
    {
        _context.Libros.Add(libro);
        await _context.SaveChangesAsync();
        return libro;
    }

    public async Task UpdateAsync(Libro libro)
    {
        _context.Libros.Update(libro);
        await _context.SaveChangesAsync();
    }
}
