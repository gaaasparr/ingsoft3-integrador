using System.ComponentModel.DataAnnotations;

namespace BibliotecaApi.Models;

// Lo que manda el front para pedir un préstamo. Es un DTO aparte para que el
// cliente no pueda mandar fechas ni el campo Devuelto: eso lo decide el servidor.
// Es una clase común (no un record posicional): con records, ASP.NET exige que los
// atributos de validación estén en el constructor y si no, tira 500 en cada request.
public class PrestamoRequest
{
    [Range(1, int.MaxValue)]
    public int LibroId { get; set; }

    [Required, MaxLength(100)]
    public string Socio { get; set; } = string.Empty;
}
