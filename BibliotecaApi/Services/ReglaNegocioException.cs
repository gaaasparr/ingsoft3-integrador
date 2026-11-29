namespace BibliotecaApi.Services;

// Excepción propia para "se rompió una regla de negocio".
// El controller la traduce a HTTP 400, así distinguimos un error del usuario
// (ej: libro sin stock) de un error del servidor (500).
public class ReglaNegocioException : Exception
{
    public ReglaNegocioException(string mensaje) : base(mensaje) { }
}
