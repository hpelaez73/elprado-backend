# Delta de especificación

## ADDED Requirements

### Requirement: Fechas en hora local de Argentina en el motor cliente
Las fechas del motor cliente SHALL representar la hora local de Argentina, y SHALL NOT identificarse como UTC en nombres de columnas, dominios ni parámetros. Al insertar una fila, una fecha omitida que tenga valor predeterminado SHALL tomar la hora local del servidor. Las demás SHALL ser informadas por el procedimiento o componente que realiza el cambio.

#### Scenario: Fecha generada
- **WHEN** el motor registra una auditoría, un evento de bloqueo, un alta con fecha omitida o la configuración del entorno
- **THEN** el valor almacenado coincide con la hora local de Argentina que marca el servidor durante la operación, con tolerancia de un segundo

#### Scenario: Nombres instalados
- **WHEN** se inspecciona el catálogo de una instalación nueva
- **THEN** ninguna columna, dominio ni parámetro del motor contiene el sufijo `_UTC`

#### Scenario: Auditoría de un DDL directo
- **WHEN** un usuario confirma un DDL auditable desde cualquier herramienta
- **THEN** su auditoría contiene la hora local de Argentina que marca el servidor durante el evento

#### Scenario: Restauración de un backup
- **WHEN** se respalda y restaura la base
- **THEN** las fechas almacenadas son idénticas a las originales

### Requirement: Zona horaria y reloj del servidor del motor cliente
El servidor Firebird del motor cliente SHALL tener configurada la zona horaria de Argentina y su reloj sincronizado con una fuente de hora confiable. Ambos SHALL verificarse por separado antes de instalar con datos reales y después de cambiar el servidor, su zona o su fuente de hora. El motor SHALL NOT suponerse capaz de detectar una configuración incorrecta.

#### Scenario: Servidor verificado
- **WHEN** la zona configurada es la de Argentina y la hora del servidor difiere como máximo cinco segundos de la referencia
- **THEN** el servidor se considera apto y se registran la zona, la diferencia medida, la referencia y la fecha de la verificación

#### Scenario: Zona distinta con la misma hora
- **WHEN** la hora coincide pero la zona configurada no es la de Argentina
- **THEN** el servidor no se considera apto hasta corregir la zona y repetir la verificación

#### Scenario: Reloj desviado
- **WHEN** la zona es correcta pero la diferencia con la referencia supera el límite
- **THEN** el servidor no se considera apto hasta corregir el reloj y repetir la verificación

### Requirement: Intercambio de fechas con .NET en el motor cliente
Un componente .NET SHALL convertir estas fechas entre UTC y la zona horaria de Argentina de forma explícita, sin depender de la zona del equipo donde se ejecuta. SHALL escribir sólo a partir de un instante UTC inequívoco. Al leer, SHALL obtener un instante UTC únicamente cuando la hora local corresponde a uno solo; SHALL NOT elegir en silencio un instante para una hora ambigua ni ajustar una inexistente.

#### Scenario: Ida y vuelta con hora local única
- **WHEN** un componente .NET registra como fecha de aplicación un instante UTC cuya hora de Argentina no es ambigua, y luego lo lee
- **THEN** la lectura recupera el instante original, con la precisión de Firebird

#### Scenario: Escritura en una hora repetida
- **WHEN** el instante UTC corresponde a una hora de Argentina que ocurre dos veces por un cambio horario
- **THEN** se guarda esa hora local y no se garantiza recuperar el instante original

#### Scenario: Lectura de una hora ambigua
- **WHEN** se lee una hora local que corresponde a dos instantes UTC
- **THEN** se conserva la hora local, se la informa como ambigua con sus dos instantes posibles y no se devuelve uno como cierto

#### Scenario: Lectura de una hora inexistente
- **WHEN** se lee una hora local omitida por un cambio horario
- **THEN** se conserva la hora local, se la informa como inexistente sin instante UTC y no se modifica el registro

#### Scenario: Escritura sin instante inequívoco
- **WHEN** se intenta escribir una fecha .NET que no está identificada como UTC ni incluye su desplazamiento
- **THEN** el componente la rechaza antes de enviarla a la base

### Requirement: Fecha de actualización de hashes locales
`FECHA_ACTUALIZACION` de `DB_HASHES_OBJETOS` SHALL representar el último cambio de los hashes, la existencia o la versión de canonicalización de la fila. En un alta, el motor SHALL asignarla si se omite. En una modificación, el componente que cambia la fila SHALL informarla en la misma sentencia; el motor no la renueva ni rechaza su omisión.

#### Scenario: Alta de un hash
- **WHEN** se inserta una fila sin informar la fecha
- **THEN** toma la hora local del servidor

#### Scenario: Modificación o baja lógica
- **WHEN** el componente que inicializa la baseline, consolida o refresca el estado modifica la fila
- **THEN** informa la fecha del cambio en la misma sentencia

#### Scenario: Fecha omitida al modificar
- **WHEN** una modificación no informa la fecha
- **THEN** la fila conserva la fecha anterior, que no representa ese último cambio

#### Scenario: DDL directo
- **WHEN** se confirma un DDL directo
- **THEN** la auditoría registra su fecha, y ni los hashes ni su fecha de actualización cambian automáticamente

### Requirement: Fechas anteriores al contrato en el motor cliente
Los registros de una base instalada antes de este contrato SHALL permanecer sin conversión ni corrección automática. La presencia de columnas con sufijo `_UTC` SHALL identificar esa instalación.

#### Scenario: Base anterior
- **WHEN** se inspecciona una base instalada con la versión anterior
- **THEN** sus columnas `_UTC` la identifican y sus registros permanecen sin cambios
