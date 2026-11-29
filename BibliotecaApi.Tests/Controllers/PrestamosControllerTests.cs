using BibliotecaApi.Controllers;
using BibliotecaApi.Models;
using BibliotecaApi.Services;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace BibliotecaApi.Tests.Controllers;

// Verifica que el controller traduzca bien las excepciones del servicio a
// códigos HTTP. El servicio se mockea: sus reglas ya se prueban en PrestamoServiceTests.
public class PrestamosControllerTests
{
    private readonly Mock<IPrestamoService> _service = new();
    private readonly PrestamosController _controller;

    public PrestamosControllerTests()
    {
        _controller = new PrestamosController(_service.Object);
    }

    [Fact]
    public async Task Prestar_ServicioOk_DevuelveOk()
    {
        // Arrange
        _service.Setup(s => s.PrestarAsync(1, "ana")).ReturnsAsync(new Prestamo { Id = 5 });

        // Act
        var resultado = await _controller.Prestar(new PrestamoRequest { LibroId = 1, Socio = "ana" });

        // Assert
        Assert.IsType<OkObjectResult>(resultado.Result);
    }

    [Fact]
    public async Task Prestar_ReglaDeNegocioRota_DevuelveBadRequest()
    {
        // Arrange
        _service.Setup(s => s.PrestarAsync(1, "ana"))
            .ThrowsAsync(new ReglaNegocioException("sin stock"));

        // Act
        var resultado = await _controller.Prestar(new PrestamoRequest { LibroId = 1, Socio = "ana" });

        // Assert
        Assert.IsType<BadRequestObjectResult>(resultado.Result);
    }

    [Fact]
    public async Task Devolver_PrestamoInexistente_DevuelveNotFound()
    {
        // Arrange
        _service.Setup(s => s.DevolverAsync(99)).ThrowsAsync(new KeyNotFoundException());

        // Act
        var resultado = await _controller.Devolver(99);

        // Assert
        Assert.IsType<NotFoundObjectResult>(resultado.Result);
    }
}
