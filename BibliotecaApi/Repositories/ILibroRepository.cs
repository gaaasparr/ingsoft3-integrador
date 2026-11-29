using BibliotecaApi.Models;

namespace BibliotecaApi.Repositories;

// Interfaz = el "contrato" de acceso a datos. El servicio depende de esto y no
// de EF Core, por eso en los tests unitarios se puede reemplazar con un mock (Moq).
public interface ILibroRepository
{
    Task<List<Libro>> GetAllAsync();
    Task<Libro?> GetByIdAsync(int id);
    Task<Libro> AddAsync(Libro libro);
    Task UpdateAsync(Libro libro);
}
