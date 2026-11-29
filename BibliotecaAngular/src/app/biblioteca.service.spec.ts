import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { BibliotecaService } from './biblioteca.service';
import { environment } from '../environments/environment';

// Tests del servicio HTTP. HttpTestingController intercepta las llamadas:
// no se hace ningún request real, se verifica URL, método y body.
describe('BibliotecaService', () => {
  // En Karma no se carga assets/env.js, así que environment usa el valor por defecto.
  const api = environment.apiUrl;
  let service: BibliotecaService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(BibliotecaService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    // Falla si quedó algún request sin verificar.
    http.verify();
  });

  it('getLibros_ApiResponde_HaceGetALaUrlDeEnvironment', () => {
    // Arrange
    let cantidad = 0;

    // Act
    service.getLibros().subscribe((libros) => (cantidad = libros.length));
    const req = http.expectOne(`${api}/api/libros`);
    req.flush([{ id: 1, titulo: 'Rayuela', autor: 'Cortázar', stock: 2 }]);

    // Assert
    expect(req.request.method).toBe('GET');
    expect(cantidad).toBe(1);
  });

  it('prestar_LibroYSocio_HacePostConLibroIdYSocio', () => {
    // Act
    service.prestar(3, 'ana').subscribe();
    const req = http.expectOne(`${api}/api/prestamos`);
    req.flush({});

    // Assert
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ libroId: 3, socio: 'ana' });
  });

  it('devolver_IdDePrestamo_HacePostAlEndpointDevolver', () => {
    // Act
    service.devolver(7).subscribe();
    const req = http.expectOne(`${api}/api/prestamos/7/devolver`);
    req.flush({});

    // Assert
    expect(req.request.method).toBe('POST');
  });

  it('crearLibro_LibroNuevo_HacePostConElLibro', () => {
    // Arrange
    const libro = { titulo: 'Ficciones', autor: 'Borges', stock: 1 };

    // Act
    service.crearLibro(libro).subscribe();
    const req = http.expectOne(`${api}/api/libros`);
    req.flush({ id: 1, ...libro });

    // Assert
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(libro);
  });
});
