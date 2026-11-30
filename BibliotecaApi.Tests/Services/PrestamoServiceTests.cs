using BibliotecaApi.Models;
using BibliotecaApi.Repositories;
using BibliotecaApi.Services;
using Moq;

namespace BibliotecaApi.Tests.Services;

// Tests unitarios de las reglas de negocio.
// Los repositorios se reemplazan con mocks (Moq): no hay base de datos, solo
// se prueba la lógica de PrestamoService. Cada test sigue Arrange / Act / Assert.
public class PrestamoServiceTests
{
    private readonly Mock<ILibroRepository> _libroRepo = new();
    private readonly Mock<IPrestamoRepository> _prestamoRepo = new();
    private readonly PrestamoService _service;

    public PrestamoServiceTests()
    {
        // AddAsync devuelve el mismo préstamo que recibe (como haría la base).
        _prestamoRepo
            .Setup(r => r.AddAsync(It.IsAny<Prestamo>()))
            .ReturnsAsync((Prestamo p) => p);

        _service = new PrestamoService(_libroRepo.Object, _prestamoRepo.Object);
    }

    private Libro DadoUnLibro(int stock)
    {
        var libro = new Libro { Id = 1, Titulo = "Rayuela", Autor = "Cortázar", Stock = stock };
        _libroRepo.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(libro);
        return libro;
    }

    private void DadoQueElSocioTienePrestamosActivos(string socio, int cantidad) =>
        _prestamoRepo.Setup(r => r.CountActivosBySocioAsync(socio)).ReturnsAsync(cantidad);

    // ---------- Regla: no se presta un libro con Stock 0 ----------

    [Fact]
    public async Task PrestarAsync_LibroSinStock_LanzaReglaNegocioException()
    {
        // Arrange
        DadoUnLibro(stock: 0);
        DadoQueElSocioTienePrestamosActivos("ana", 0);

        // Act
        var accion = () => _service.PrestarAsync(1, "ana");

        // Assert
        await Assert.ThrowsAsync<ReglaNegocioException>(accion);
        _prestamoRepo.Verify(r => r.AddAsync(It.IsAny<Prestamo>()), Times.Never);
        _libroRepo.Verify(r => r.UpdateAsync(It.IsAny<Libro>()), Times.Never);
    }

    // ---------- Regla: máximo 3 préstamos activos por socio ----------

    [Fact]
    public async Task PrestarAsync_SocioConTresPrestamosActivos_LanzaReglaNegocioException()
    {
        // Arrange
        DadoUnLibro(stock: 5);
        DadoQueElSocioTienePrestamosActivos("ana", 3);

        // Act
        var accion = () => _service.PrestarAsync(1, "ana");

        // Assert
        await Assert.ThrowsAsync<ReglaNegocioException>(accion);
        _prestamoRepo.Verify(r => r.AddAsync(It.IsAny<Prestamo>()), Times.Never);
    }

    [Fact]
    public async Task PrestarAsync_SocioConDosPrestamosActivos_CreaElPrestamo()
    {
        // Arrange: caso límite, con 2 activos todavía puede llevarse el tercero.
        DadoUnLibro(stock: 5);
        DadoQueElSocioTienePrestamosActivos("ana", 2);

        // Act
        var prestamo = await _service.PrestarAsync(1, "ana");

        // Assert
        Assert.Equal("ana", prestamo.Socio);
        Assert.False(prestamo.Devuelto);
        _prestamoRepo.Verify(r => r.AddAsync(It.IsAny<Prestamo>()), Times.Once);
    }

    // ---------- Regla: FechaDevolucion = FechaPrestamo + 14 días ----------

    [Fact]
    public async Task PrestarAsync_DatosValidos_FechaDevolucionEsCatorceDiasDespues()
    {
        // Arrange
        DadoUnLibro(stock: 1);
        DadoQueElSocioTienePrestamosActivos("ana", 0);

        // Act
        var prestamo = await _service.PrestarAsync(1, "ana");

        // Assert
        Assert.Equal(TimeSpan.FromDays(14), prestamo.FechaDevolucion - prestamo.FechaPrestamo);
    }

    // ---------- Regla: al prestar baja el stock ----------

    [Fact]
    public async Task PrestarAsync_DatosValidos_BajaElStockEnUno()
    {
        // Arrange
        var libro = DadoUnLibro(stock: 2);
        DadoQueElSocioTienePrestamosActivos("ana", 0);

        // Act
        await _service.PrestarAsync(1, "ana");

        // Assert
        // DEMO (PR de práctica, NO mergear): espera 2 a propósito para que el test falle
        // y ver que el pipeline aborta el build y los pasos siguientes.
        Assert.Equal(2, libro.Stock);
        _libroRepo.Verify(r => r.UpdateAsync(It.Is<Libro>(l => l.Stock == 1)), Times.Once);
    }

    [Fact]
    public async Task PrestarAsync_LibroInexistente_LanzaKeyNotFoundException()
    {
        // Arrange
        _libroRepo.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Libro?)null);

        // Act
        var accion = () => _service.PrestarAsync(99, "ana");

        // Assert
        await Assert.ThrowsAsync<KeyNotFoundException>(accion);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task PrestarAsync_SocioVacio_LanzaReglaNegocioException(string socio)
    {
        // Arrange
        DadoUnLibro(stock: 1);

        // Act
        var accion = () => _service.PrestarAsync(1, socio);

        // Assert
        await Assert.ThrowsAsync<ReglaNegocioException>(accion);
    }

    // ---------- Regla: al devolver sube el stock ----------

    [Fact]
    public async Task DevolverAsync_PrestamoActivo_SubeElStockYMarcaDevuelto()
    {
        // Arrange
        var libro = DadoUnLibro(stock: 0);
        var prestamo = new Prestamo { Id = 10, LibroId = 1, Socio = "ana", Devuelto = false };
        _prestamoRepo.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(prestamo);

        // Act
        var resultado = await _service.DevolverAsync(10);

        // Assert
        Assert.True(resultado.Devuelto);
        Assert.Equal(1, libro.Stock);
        _libroRepo.Verify(r => r.UpdateAsync(libro), Times.Once);
        _prestamoRepo.Verify(r => r.UpdateAsync(prestamo), Times.Once);
    }

    [Fact]
    public async Task DevolverAsync_PrestamoYaDevuelto_LanzaReglaNegocioExceptionYNoSumaStock()
    {
        // Arrange
        var libro = DadoUnLibro(stock: 3);
        var prestamo = new Prestamo { Id = 10, LibroId = 1, Socio = "ana", Devuelto = true };
        _prestamoRepo.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(prestamo);

        // Act
        var accion = () => _service.DevolverAsync(10);

        // Assert
        await Assert.ThrowsAsync<ReglaNegocioException>(accion);
        Assert.Equal(3, libro.Stock);
    }

    [Fact]
    public async Task DevolverAsync_PrestamoInexistente_LanzaKeyNotFoundException()
    {
        // Arrange
        _prestamoRepo.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Prestamo?)null);

        // Act
        var accion = () => _service.DevolverAsync(99);

        // Assert
        await Assert.ThrowsAsync<KeyNotFoundException>(accion);
    }
}
