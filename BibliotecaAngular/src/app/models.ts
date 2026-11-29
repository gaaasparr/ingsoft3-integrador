// Mismas formas que las entidades del back (System.Text.Json las serializa en camelCase).
export interface Libro {
  id: number;
  titulo: string;
  autor: string;
  stock: number;
}

export interface Prestamo {
  id: number;
  libroId: number;
  libro?: Libro;
  socio: string;
  fechaPrestamo: string;
  fechaDevolucion: string;
  devuelto: boolean;
}
