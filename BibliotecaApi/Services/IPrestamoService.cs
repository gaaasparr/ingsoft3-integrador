using BibliotecaApi.Models;

namespace BibliotecaApi.Services;

public interface IPrestamoService
{
    Task<List<Prestamo>> ListarAsync();
    Task<Prestamo> PrestarAsync(int libroId, string socio);
    Task<Prestamo> DevolverAsync(int prestamoId);
}
