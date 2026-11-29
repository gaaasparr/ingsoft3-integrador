import { Component, OnInit, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { BibliotecaService } from './biblioteca.service';
import { Libro, Prestamo } from './models';

// Una sola pantalla con dos secciones: libros (listar/crear) y préstamos (prestar/devolver).
// No hay reglas de negocio acá: las valida la API y el front solo muestra el mensaje de error.
@Component({
  selector: 'app-root',
  imports: [FormsModule, DatePipe],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App implements OnInit {
  private readonly service = inject(BibliotecaService);

  // Signals: la app es "zoneless", así que el estado que llega por HTTP va en
  // signals para que Angular sepa cuándo redibujar.
  readonly libros = signal<Libro[]>([]);
  readonly prestamos = signal<Prestamo[]>([]);
  readonly error = signal<string | null>(null);

  // Campos de los formularios (enlazados con ngModel).
  nuevoLibro = { titulo: '', autor: '', stock: 1 };
  libroIdAPrestar: number | null = null;
  socio = '';

  ngOnInit(): void {
    this.recargar();
  }

  // Después de cada acción se recargan las dos listas: prestar/devolver cambia el stock.
  recargar(): void {
    this.service.getLibros().subscribe({
      next: (libros) => this.libros.set(libros),
      error: (e) => this.mostrarError(e),
    });
    this.service.getPrestamos().subscribe({
      next: (prestamos) => this.prestamos.set(prestamos),
      error: (e) => this.mostrarError(e),
    });
  }

  crearLibro(): void {
    this.error.set(null);
    this.service.crearLibro(this.nuevoLibro).subscribe({
      next: () => {
        this.nuevoLibro = { titulo: '', autor: '', stock: 1 };
        this.recargar();
      },
      error: (e) => this.mostrarError(e),
    });
  }

  prestar(): void {
    if (this.libroIdAPrestar === null) return;
    this.error.set(null);
    this.service.prestar(this.libroIdAPrestar, this.socio).subscribe({
      next: () => {
        this.socio = '';
        this.recargar();
      },
      error: (e) => this.mostrarError(e),
    });
  }

  devolver(prestamo: Prestamo): void {
    this.error.set(null);
    this.service.devolver(prestamo.id).subscribe({
      next: () => this.recargar(),
      error: (e) => this.mostrarError(e),
    });
  }

  // La API responde { mensaje: "..." } cuando se rompe una regla (400) o no existe algo (404).
  // Si falla la validación automática de ASP.NET (ej: socio vacío) viene { title: "..." }.
  private mostrarError(e: HttpErrorResponse): void {
    this.error.set(e.error?.mensaje ?? e.error?.title ?? 'No se pudo conectar con la API.');
  }
}
