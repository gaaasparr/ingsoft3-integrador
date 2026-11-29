using BibliotecaApi.Models;
using BibliotecaApi.Services;
using Microsoft.AspNetCore.Mvc;

namespace BibliotecaApi.Controllers;

// El controller solo traduce HTTP <-> servicio. Las reglas están en PrestamoService.
[ApiController]
[Route("api/[controller]")]
public class PrestamosController : ControllerBase
{
    private readonly IPrestamoService _service;

    public PrestamosController(IPrestamoService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<List<Prestamo>>> GetAll() => await _service.ListarAsync();

    [HttpPost]
    public async Task<ActionResult<Prestamo>> Prestar(PrestamoRequest request)
    {
        try
        {
            var prestamo = await _service.PrestarAsync(request.LibroId, request.Socio);
            return Ok(prestamo);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { mensaje = ex.Message });
        }
        catch (ReglaNegocioException ex)
        {
            // 400: el pedido es válido en forma pero rompe una regla (sin stock, >3 activos).
            return BadRequest(new { mensaje = ex.Message });
        }
    }

    [HttpPost("{id:int}/devolver")]
    public async Task<ActionResult<Prestamo>> Devolver(int id)
    {
        try
        {
            return Ok(await _service.DevolverAsync(id));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { mensaje = ex.Message });
        }
        catch (ReglaNegocioException ex)
        {
            return BadRequest(new { mensaje = ex.Message });
        }
    }
}
