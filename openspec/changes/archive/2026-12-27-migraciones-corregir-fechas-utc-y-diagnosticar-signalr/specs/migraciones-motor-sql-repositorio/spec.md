# Delta de especificación

## ADDED Requirements

### Requirement: Fechas en hora local de Argentina en el repositorio central
Las fechas del repositorio central SHALL representar la hora local de Argentina, y SHALL NOT identificarse como UTC en nombres de columnas, dominios ni parámetros. Al insertar una fila, una fecha omitida que tenga valor predeterminado SHALL tomar la hora local del servidor. Las demás SHALL ser informadas por el procedimiento o componente que realiza el cambio.

#### Scenario: Fecha generada
- **WHEN** el repositorio registra un alta, una creación, una confirmación, una resolución o un cambio con la fecha omitida
- **THEN** el valor almacenado coincide con la hora local de Argentina que marca el servidor durante la operación, con tolerancia de un segundo

#### Scenario: Nombres instalados
- **WHEN** se inspecciona el catálogo de una instalación nueva
- **THEN** ninguna columna, dominio ni parámetro del repositorio contiene el sufijo `_UTC`

#### Scenario: Restauración de un backup
- **WHEN** se respalda y restaura la base
- **THEN** las fechas almacenadas son idénticas a las originales

### Requirement: Zona horaria y reloj del servidor del repositorio central
El servidor Firebird del repositorio central SHALL tener configurada la zona horaria de Argentina y su reloj sincronizado con una fuente de hora confiable. Ambos SHALL verificarse por separado antes de instalar con datos reales y después de cambiar el servidor, su zona o su fuente de hora. El motor SHALL NOT suponerse capaz de detectar una configuración incorrecta.

#### Scenario: Servidor verificado
- **WHEN** la zona configurada es la de Argentina y la hora del servidor difiere como máximo cinco segundos de la referencia
- **THEN** el servidor se considera apto y se registran la zona, la diferencia medida, la referencia y la fecha de la verificación

#### Scenario: Zona distinta con la misma hora
- **WHEN** la hora coincide pero la zona configurada no es la de Argentina
- **THEN** el servidor no se considera apto hasta corregir la zona y repetir la verificación

#### Scenario: Reloj desviado
- **WHEN** la zona es correcta pero la diferencia con la referencia supera el límite
- **THEN** el servidor no se considera apto hasta corregir el reloj y repetir la verificación

### Requirement: Intercambio de fechas con .NET en el repositorio central
Un componente .NET SHALL convertir estas fechas entre UTC y la zona horaria de Argentina de forma explícita, sin depender de la zona del equipo donde se ejecuta. SHALL escribir sólo a partir de un instante UTC inequívoco. Al leer, SHALL obtener un instante UTC únicamente cuando la hora local corresponde a uno solo; SHALL NOT elegir en silencio un instante para una hora ambigua ni ajustar una inexistente.

#### Scenario: Ida y vuelta con hora local única
- **WHEN** un componente .NET registra como fecha de aplicación o de detección un instante UTC cuya hora de Argentina no es ambigua, y luego lo lee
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

### Requirement: Fecha de actualización del hash oficial
`FECHA_ACTUALIZACION` de `DB_HASHES_OBJETOS` SHALL representar la última alta o modificación del hash oficial vigente. En un alta, el repositorio SHALL asignarla si se omite. En una modificación, el servicio que publica SHALL informarla en la misma sentencia que cambia el hash y su script; el repositorio no la renueva ni rechaza su omisión.

#### Scenario: Alta publicada
- **WHEN** se registra el hash de un ALTA publicada sin informar la fecha
- **THEN** toma la hora local del servidor

#### Scenario: Modificación publicada
- **WHEN** el servicio registra el hash de una MODIFICACION publicada
- **THEN** informa la fecha en la misma sentencia y la fila conserva ese valor

#### Scenario: Fecha omitida al modificar
- **WHEN** la modificación del hash no informa la fecha
- **THEN** la fila conserva la fecha anterior, que no representa ese último cambio

#### Scenario: Corrección posterior de la fecha
- **WHEN** se intenta cambiar sólo la fecha después de registrar una MODIFICACION cuyos hashes anterior y resultante difieren
- **THEN** el repositorio rechaza la operación por falta de una transición publicada que la respalde

#### Scenario: Baja publicada
- **WHEN** se elimina el hash vigente por una BAJA publicada
- **THEN** no queda fila ni fecha de actualización, y la fecha del hecho consta en la publicación

### Requirement: Fechas anteriores al contrato en el repositorio central
Los registros de una base instalada antes de este contrato SHALL permanecer sin conversión ni corrección automática. La presencia de columnas con sufijo `_UTC` SHALL identificar esa instalación.

#### Scenario: Base anterior
- **WHEN** se inspecciona una base instalada con la versión anterior
- **THEN** sus columnas `_UTC` la identifican y sus registros permanecen sin cambios

## MODIFIED Requirements

### Requirement: Publicación durable y consolidación independiente
El repositorio SHALL registrar cada publicación central confirmada en `DB_PUBLICACIONES_MIGRACIONES` con operación única, script único, origen, autor, fecha en hora local de Argentina y consolidación `PENDIENTE` o `CONSOLIDADA`. SHALL registrar sus auditorías de origen en `DB_PUBLICACIONES_AUDITORIAS`, únicas por operación y auditoría. La ejecución por entorno SHALL conservarse separadamente y la reconciliación SHALL permanecer fuera de alcance.

#### Scenario: Interrupción tras la confirmación central
- **WHEN** se confirma la publicación central y falla la comunicación antes de la consolidación local
- **THEN** permanece una operación durable pendiente que puede identificarse sin crear un segundo script

#### Scenario: Consolidación válida
- **WHEN** la misma operación confirma su consolidación local
- **THEN** el repositorio registra únicamente la transición permitida de `PENDIENTE` a `CONSOLIDADA` sin alterar el contenido oficial
