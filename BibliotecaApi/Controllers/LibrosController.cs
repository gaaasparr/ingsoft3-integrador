using BibliotecaApi.Models;
using BibliotecaApi.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace BibliotecaApi.Controllers;

// Libros no tiene reglas de negocio (solo listar y crear), por eso el controller
// usa el repositorio directo: un servicio en el medio sería un "pasamanos".
[ApiController]
[Route("api/[controller]")]
public class LibrosController : ControllerBase
{
    private readonly ILibroRepository _libros;

    public LibrosController(ILibroRepository libros)
    {
        _libros = libros;
    }

    [HttpGet]
    public async Task<ActionResult<List<Libro>>> GetAll() => await _libros.GetAllAsync();

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Libro>> GetById(int id)
    {
        var libro = await _libros.GetByIdAsync(id);
        return libro is null ? NotFound() : libro;
    }

    // [ApiController] valida los DataAnnotations de Libro (Required, Range)
    // y responde 400 solo, antes de entrar a este método.
    [HttpPost]
    public async Task<ActionResult<Libro>> Create(Libro libro)
    {
        libro.Id = 0; // el Id lo genera la base, no el cliente
        var creado = await _libros.AddAsync(libro);
        return CreatedAtAction(nameof(GetById), new { id = creado.Id }, creado);
    }
}
