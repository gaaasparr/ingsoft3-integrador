import { TestBed, ComponentFixture } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { of, throwError } from 'rxjs';
import { App } from './app';
import { BibliotecaService } from './biblioteca.service';
import { Libro, Prestamo } from './models';

// Tests del componente. BibliotecaService se reemplaza por un espía de Jasmine
// (el equivalente a Moq del back): el componente no sabe que no hay API real.
describe('App', () => {
  let fixture: ComponentFixture<App>;
  let component: App;
  let service: jasmine.SpyObj<BibliotecaService>;

  const libro: Libro = { id: 1, titulo: 'Rayuela', autor: 'Cortázar', stock: 2 };
  const prestamo: Prestamo = {
    id: 10, libroId: 1, libro, socio: 'ana',
    fechaPrestamo: '2026-11-01T00:00:00Z', fechaDevolucion: '2026-11-15T00:00:00Z', devuelto: false,
  };

  beforeEach(async () => {
    service = jasmine.createSpyObj<BibliotecaService>('BibliotecaService', [
      'getLibros', 'getPrestamos', 'crearLibro', 'prestar', 'devolver',
    ]);
    service.getLibros.and.returnValue(of([libro]));
    service.getPrestamos.and.returnValue(of([prestamo]));

    await TestBed.configureTestingModule({
      imports: [App],
      providers: [{ provide: BibliotecaService, useValue: service }],
    }).compileComponents();

    fixture = TestBed.createComponent(App);
    component = fixture.componentInstance;
  });

  // Helper: busca un elemento por su atributo data-cy.
  const $ = (cy: string) => fixture.nativeElement.querySelectorAll(`[data-cy="${cy}"]`);

  it('ngOnInit_ApiDevuelveDatos_MuestraLibrosYPrestamos', async () => {
    // Act
    await fixture.whenStable();

    // Assert
    expect($('fila-libro').length).toBe(1);
    expect($('fila-prestamo').length).toBe(1);
    expect($('stock')[0].textContent).toContain('2');
  });

  it('prestar_ApiRechazaPorReglaDeNegocio_MuestraElMensajeDeLaApi', async () => {
    // Arrange
    await fixture.whenStable();
    service.prestar.and.returnValue(
      throwError(() => new HttpErrorResponse({ status: 400, error: { mensaje: 'El libro no tiene stock.' } })),
    );
    component.libroIdAPrestar = 1;
    component.socio = 'ana';

    // Act
    component.prestar();
    await fixture.whenStable();

    // Assert
    expect($('error')[0].textContent).toContain('El libro no tiene stock.');
  });

  it('prestar_ApiOk_RecargaLasListasYLimpiaElSocio', async () => {
    // Arrange
    await fixture.whenStable();
    service.prestar.and.returnValue(of(prestamo));
    component.libroIdAPrestar = 1;
    component.socio = 'ana';
    service.getLibros.calls.reset();

    // Act
    component.prestar();

    // Assert
    expect(service.prestar).toHaveBeenCalledWith(1, 'ana');
    expect(service.getLibros).toHaveBeenCalledTimes(1);
    expect(component.socio).toBe('');
  });

  it('prestar_SinLibroElegido_NoLlamaALaApi', () => {
    // Arrange
    component.libroIdAPrestar = null;

    // Act
    component.prestar();

    // Assert
    expect(service.prestar).not.toHaveBeenCalled();
  });

  it('devolver_ClickEnDevolver_LlamaALaApiConElIdDelPrestamo', async () => {
    // Arrange
    await fixture.whenStable();
    service.devolver.and.returnValue(of({ ...prestamo, devuelto: true }));

    // Act
    $('btn-devolver')[0].click();

    // Assert
    expect(service.devolver).toHaveBeenCalledWith(10);
  });

  it('crearLibro_ApiOk_LimpiaElFormularioYRecarga', async () => {
    // Arrange
    await fixture.whenStable();
    service.crearLibro.and.returnValue(of({ ...libro, id: 2 }));
    component.nuevoLibro = { titulo: 'Ficciones', autor: 'Borges', stock: 3 };

    // Act
    component.crearLibro();

    // Assert
    expect(service.crearLibro).toHaveBeenCalledWith({ titulo: 'Ficciones', autor: 'Borges', stock: 3 });
    expect(component.nuevoLibro.titulo).toBe('');
  });

  it('crearLibro_ApiRechazaPorValidacion_MuestraElTitleDelError', async () => {
    // Arrange: formato ProblemDetails que devuelve [ApiController] cuando falla un DataAnnotation.
    await fixture.whenStable();
    service.crearLibro.and.returnValue(
      throwError(() => new HttpErrorResponse({ status: 400, error: { title: 'One or more validation errors occurred.' } })),
    );

    // Act
    component.crearLibro();
    await fixture.whenStable();

    // Assert
    expect($('error')[0].textContent).toContain('validation errors');
  });

  it('recargar_ApiCaida_MuestraErrorGenerico', async () => {
    // Arrange: status 0 = no hubo respuesta (API apagada o CORS).
    service.getLibros.and.returnValue(throwError(() => new HttpErrorResponse({ status: 0 })));

    // Act
    await fixture.whenStable();

    // Assert
    expect($('error')[0].textContent).toContain('No se pudo conectar con la API.');
  });
});
