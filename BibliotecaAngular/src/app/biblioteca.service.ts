import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../environments/environment';
import { Libro, Prestamo } from './models';

// Único punto que habla con la API. El componente no conoce URLs ni HttpClient,
// así que en sus tests este servicio se reemplaza por un espía (igual que Moq en el back).
@Injectable({ providedIn: 'root' })
export class BibliotecaService {
  private readonly http = inject(HttpClient);
  // URL base sacada de environment (que a su vez la lee de assets/env.js).
  // Se quita la barra final para no armar URLs con "//api".
  private readonly api = environment.apiUrl.replace(/\/+$/, '');

  getLibros(): Observable<Libro[]> {
    return this.http.get<Libro[]>(`${this.api}/api/libros`);
  }

  crearLibro(libro: Omit<Libro, 'id'>): Observable<Libro> {
    return this.http.post<Libro>(`${this.api}/api/libros`, libro);
  }

  getPrestamos(): Observable<Prestamo[]> {
    return this.http.get<Prestamo[]>(`${this.api}/api/prestamos`);
  }

  prestar(libroId: number, socio: string): Observable<Prestamo> {
    return this.http.post<Prestamo>(`${this.api}/api/prestamos`, { libroId, socio });
  }

  devolver(prestamoId: number): Observable<Prestamo> {
    return this.http.post<Prestamo>(`${this.api}/api/prestamos/${prestamoId}/devolver`, {});
  }
}
