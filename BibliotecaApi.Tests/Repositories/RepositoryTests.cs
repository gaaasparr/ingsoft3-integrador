using BibliotecaApi.Data;
using BibliotecaApi.Models;
using BibliotecaApi.Repositories;
using Microsoft.EntityFrameworkCore;

namespace BibliotecaApi.Tests.Repositories;

// Tests de los repositorios contra EF Core InMemory.
// Acá no se mockea nada: se usa una base en memoria real para verificar que las
// consultas LINQ devuelven lo correcto. Cada test usa una base nueva (Guid) para
// que no se pisen entre sí.
public class RepositoryTests
{
    private static BibliotecaContext CrearContexto()
    {
        var options = new DbContextOptionsBuilder<BibliotecaContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new BibliotecaContext(options);
    }

    [Fact]
    public async Task LibroAddAsync_LibroNuevo_LoGuardaConId()
    {
        // Arrange
        using var context = CrearContexto();
        var repo = new LibroRepository(context);

        // Act
        var libro = await repo.AddAsync(new Libro { Titulo = "Ficciones", Autor = "Borges", Stock = 2 });

        // Assert
        Assert.True(libro.Id > 0);
        Assert.Single(await repo.GetAllAsync());
    }

    [Fact]
    public async Task LibroGetAllAsync_VariosLibros_LosDevuelveOrdenadosPorTitulo()
    {
        // Arrange
        using var context = CrearContexto();
        context.Libros.AddRange(
            new Libro { Titulo = "Zama", Autor = "Di Benedetto", Stock = 1 },
            new Libro { Titulo = "Aleph", Autor = "Borges", Stock = 1 });
        await context.SaveChangesAsync();
        var repo = new LibroRepository(context);

        // Act
        var libros = await repo.GetAllAsync();

        // Assert
        Assert.Equal(new[] { "Aleph", "Zama" }, libros.Select(l => l.Titulo));
    }

    [Fact]
    public async Task CountActivosBySocioAsync_PrestamosMezclados_CuentaSoloLosActivosDelSocio()
    {
        // Arrange: ana tiene 2 activos y 1 devuelto; beto tiene 1 activo.
        using var context = CrearContexto();
        context.Prestamos.AddRange(
            new Prestamo { LibroId = 1, Socio = "ana", Devuelto = false },
            new Prestamo { LibroId = 1, Socio = "ana", Devuelto = false },
            new Prestamo { LibroId = 1, Socio = "ana", Devuelto = true },
            new Prestamo { LibroId = 1, Socio = "beto", Devuelto = false });
        await context.SaveChangesAsync();
        var repo = new PrestamoRepository(context);

        // Act
        var activos = await repo.CountActivosBySocioAsync("ana");

        // Assert
        Assert.Equal(2, activos);
    }

    [Fact]
    public async Task PrestamoGetAllAsync_ConLibro_IncluyeElLibro()
    {
        // Arrange
        using var context = CrearContexto();
        var libro = new Libro { Titulo = "Rayuela", Autor = "Cortázar", Stock = 1 };
        context.Libros.Add(libro);
        await context.SaveChangesAsync();
        context.Prestamos.Add(new Prestamo { LibroId = libro.Id, Socio = "ana" });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear(); // simula un request nuevo: nada en memoria
        var repo = new PrestamoRepository(context);

        // Act
        var prestamos = await repo.GetAllAsync();

        // Assert
        Assert.Equal("Rayuela", prestamos.Single().Libro?.Titulo);
    }
}
