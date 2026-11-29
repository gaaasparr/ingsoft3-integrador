// Tests de integración de punta a punta: navegador -> front (nginx) -> API -> SQL Server.
// Prueban las reglas de negocio como las vería un usuario, con todo el stack real.
//
// Cada test CREA SUS PROPIOS DATOS con nombres únicos (sufijo con timestamp):
// no dependen de que la base esté vacía ni de datos cargados antes, así que se pueden
// correr muchas veces contra la misma base de QA sin chocar entre sí.

// Sufijo único por test, ej: "Libro-1764441234567".
const unico = (prefijo: string) => `${prefijo}-${Date.now()}`;

// ---------- Helpers: hacen lo mismo que haría un usuario en la pantalla ----------

function crearLibro(titulo: string, stock: number): void {
  cy.get('[data-cy=input-titulo]').clear().type(titulo);
  cy.get('[data-cy=input-autor]').clear().type('Autor de prueba');
  cy.get('[data-cy=input-stock]').clear().type(String(stock));
  cy.get('[data-cy=btn-crear-libro]').click();
  // Espera a que el libro aparezca en la tabla (o sea, que la API lo guardó).
  cy.contains('[data-cy=fila-libro]', titulo).should('exist');
}

function prestar(titulo: string, socio: string): void {
  // Las opciones del select tienen "Título (stock N)": se busca por título y se elige su value.
  cy.contains('[data-cy=select-libro] option', titulo)
    .invoke('val')
    .then((valor) => cy.get('[data-cy=select-libro]').select(String(valor)));
  cy.get('[data-cy=input-socio]').clear().type(socio);
  cy.get('[data-cy=btn-prestar]').click();
}

function stockDe(titulo: string) {
  return cy.contains('[data-cy=fila-libro]', titulo).find('[data-cy=stock]');
}

function filaPrestamo(titulo: string, socio: string) {
  return cy.get('[data-cy=fila-prestamo]').filter(`:contains("${titulo}"):contains("${socio}")`);
}

// ---------------------------------------------------------------------------------

describe('Biblioteca - integración', () => {
  beforeEach(() => {
    cy.visit('/');
    cy.contains('h1', 'Biblioteca');
  });

  it('crearLibro_DatosValidos_ApareceEnLaTablaConSuStock', () => {
    // Arrange
    const titulo = unico('Libro');

    // Act
    crearLibro(titulo, 3);

    // Assert
    stockDe(titulo).should('have.text', '3');
  });

  it('prestar_LibroConStock_BajaElStockYLaDevolucionEsA14Dias', () => {
    // Arrange
    const titulo = unico('Libro');
    const socio = unico('Socio');
    crearLibro(titulo, 2);

    // Act
    prestar(titulo, socio);

    // Assert: baja el stock
    stockDe(titulo).should('have.text', '1');

    // Assert: FechaDevolucion = FechaPrestamo + 14 días (celdas 3 y 4, formato dd/MM/yyyy)
    filaPrestamo(titulo, socio)
      .should('have.length', 1)
      .find('td')
      .then((celdas) => {
        const aFecha = (texto: string) => {
          const [d, m, a] = texto.trim().split('/').map(Number);
          return new Date(a, m - 1, d);
        };
        const prestado = aFecha(celdas.eq(2).text());
        const devolucion = aFecha(celdas.eq(3).text());
        const dias = Math.round((devolucion.getTime() - prestado.getTime()) / 86_400_000);
        expect(dias).to.equal(14);
      });
  });

  it('prestar_LibroSinStock_MuestraErrorYNoCreaElPrestamo', () => {
    // Arrange: libro con 1 ejemplar, que se lleva el primer socio.
    const titulo = unico('Libro');
    const primerSocio = unico('SocioA');
    const segundoSocio = unico('SocioB');
    crearLibro(titulo, 1);
    prestar(titulo, primerSocio);
    stockDe(titulo).should('have.text', '0');

    // Act
    prestar(titulo, segundoSocio);

    // Assert
    cy.get('[data-cy=error]').should('contain.text', 'no tiene stock');
    filaPrestamo(titulo, segundoSocio).should('have.length', 0);
    stockDe(titulo).should('have.text', '0');
  });

  it('prestar_SocioConTresPrestamosActivos_MuestraErrorAlCuarto', () => {
    // Arrange: el socio se lleva 3 ejemplares.
    const titulo = unico('Libro');
    const socio = unico('Socio');
    crearLibro(titulo, 10);
    for (let i = 1; i <= 3; i++) {
      prestar(titulo, socio);
      stockDe(titulo).should('have.text', String(10 - i));
    }

    // Act: intenta el cuarto
    prestar(titulo, socio);

    // Assert
    cy.get('[data-cy=error]').should('contain.text', 'ya tiene 3 préstamos activos');
    filaPrestamo(titulo, socio).should('have.length', 3);
    stockDe(titulo).should('have.text', '7');
  });

  it('devolver_PrestamoActivo_SubeElStockYQuedaComoDevuelto', () => {
    // Arrange
    const titulo = unico('Libro');
    const socio = unico('Socio');
    crearLibro(titulo, 1);
    prestar(titulo, socio);
    stockDe(titulo).should('have.text', '0');

    // Act
    filaPrestamo(titulo, socio).find('[data-cy=btn-devolver]').click();

    // Assert
    stockDe(titulo).should('have.text', '1');
    filaPrestamo(titulo, socio).find('[data-cy=devuelto]').should('exist');
  });
});
