using BibliotecaApi.Models;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaApi.Data;

// DbContext de EF Core: mapea las entidades a tablas.
// El proveedor (SQL Server o InMemory en los tests) se elige afuera, en Program.cs
// o en el test, así esta clase no sabe contra qué base corre.
public class BibliotecaContext : DbContext
{
    public BibliotecaContext(DbContextOptions<BibliotecaContext> options) : base(options) { }

    public DbSet<Libro> Libros => Set<Libro>();
    public DbSet<Prestamo> Prestamos => Set<Prestamo>();
}
