using BibliotecaApi.Data;
using BibliotecaApi.Repositories;
using BibliotecaApi.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// La connection string NO está en el repo. Se lee de la configuración, que en
// Docker/App Service llega por la variable de entorno
// ConnectionStrings__DefaultConnection (mismo nombre que en el pipeline viejo).
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Falta la connection string. Definí la variable de entorno ConnectionStrings__DefaultConnection.");
}

// EnableRetryOnFailure: reintenta errores transitorios (típicos de Azure SQL
// o de un SQL Server en contenedor que todavía está arrancando).
builder.Services.AddDbContext<BibliotecaContext>(options =>
    options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));

// Inyección de dependencias: Scoped = una instancia por request HTTP,
// igual que el DbContext que usan por adentro.
builder.Services.AddScoped<ILibroRepository, LibroRepository>();
builder.Services.AddScoped<IPrestamoRepository, PrestamoRepository>();
builder.Services.AddScoped<IPrestamoService, PrestamoService>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// CORS: el front y la API corren en dominios distintos (dos App Services),
// así que el navegador necesita que la API autorice el origen del front.
// Los orígenes permitidos se leen de la variable CorsAllowedOrigins (separados por coma):
// en local viene de appsettings.json (localhost) y en Azure del App Service
// (la URL del front de QA en la API de QA, la de PROD en la API de PROD).
var corsOrigins = (builder.Configuration["CorsAllowedOrigins"] ?? string.Empty)
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

app.Logger.LogInformation("CORS habilitado para: {Origenes}", string.Join(", ", corsOrigins));

// Aplica las migraciones pendientes de EF Core al arrancar (crea la base si no existe).
// Así una base nueva de Azure (QA o PROD) queda con las tablas creadas en el primer deploy,
// sin correr nada a mano.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<BibliotecaContext>();
    db.Database.Migrate();
}

// Swagger siempre activo: sirve para probar la API en QA y en la defensa.
app.UseSwagger();
app.UseSwaggerUI();

app.UseCors();
app.MapControllers();

// Qué versión está corriendo. El pipeline pone APP_VERSION = commit (github.sha) al desplegar
// y espera a que este endpoint lo devuelva antes de correr Cypress: así se asegura de
// testear la versión NUEVA y no la anterior que App Service todavía no reemplazó.
app.MapGet("/api/version", (IConfiguration config) =>
    new { version = config["APP_VERSION"] ?? "local" });

app.Run();
