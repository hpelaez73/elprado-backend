# migraciones-motor-sql-repositorio Specification

## Purpose

Proveer un repositorio Firebird central autónomo para scripts oficiales de Migraciones, con integridad relacional, trazabilidad durable e instalación comprobable sin dependencias JK3.

## Requirements

### Requirement: Instalación SQL autónoma y compatible
El repositorio SHALL instalarse mediante scripts versionados ejecutables con `isql` en una base Firebird 3/Dialect 3 descartable. SHALL documentar el orden de dominios, excepciones, esquema, triggers y datos iniciales, separar comandos `isql` de SQL y no requerir ni crear objetos JK3. La API SHALL NOT ejecutar instalación automáticamente.

#### Scenario: Instalación en base vacía
- **WHEN** un operador ejecuta el instalador documentado contra una base Firebird compatible vacía
- **THEN** se crea el repositorio y sus datos iniciales sin tablas, procedimientos, generadores, usuarios ni roles JK3

#### Scenario: Inicio de API
- **WHEN** inicia la API de Migraciones
- **THEN** no instala scripts ni modifica el esquema del repositorio

### Requirement: Tipos y autoría persistente
El repositorio SHALL usar tipos documentados compatibles con Firebird 3/Dialect 3. Los textos de propósito general SHALL heredar el charset predeterminado de la base; los hashes SHA-256 hexadecimales de 64 caracteres y UUID SHALL usar ASCII. La conexión del instalador puede usar UTF8 sin imponerlo como charset de almacenamiento. SHALL persistir el autor como texto de hasta 255 caracteres obtenido de `NameIdentifier` o `sub`, sin FK a usuarios, token JWT ni eliminación automática del historial.

#### Scenario: Autor autenticado válido
- **WHEN** una operación futura recibe una identidad JWT no vacía de hasta 255 caracteres
- **THEN** el repositorio puede conservar exactamente esa identidad como autor histórico independiente de tablas de usuarios

#### Scenario: Autor no persistible
- **WHEN** falta la identidad JWT o excede 255 caracteres
- **THEN** la operación futura rechaza la solicitud antes de persistir contenido oficial

### Requirement: Script oficial inmutable
El repositorio SHALL considerar publicado un script cuando la transacción central confirma su cabecera, sentencias y publicación durable vinculada. SHALL NOT usar estados `BORRADOR`, `APROBADO` ni `RECHAZADO`, y SHALL impedir modificar o borrar cabecera, sentencias, objetos declarados y auditorías de ese script mediante triggers y privilegios SQL.

#### Scenario: Confirmación central
- **WHEN** una transacción central válida confirma un script y su operación de publicación
- **THEN** el script queda identificado como oficial sin requerir un estado de aprobación adicional

#### Scenario: Alteración de contenido oficial
- **WHEN** un consumidor intenta actualizar, borrar o agregar contenido a un script publicado
- **THEN** el repositorio rechaza la operación y conserva el contenido originalmente confirmado

### Requirement: Integridad de objetos, hashes y resoluciones
El repositorio SHALL conservar un único hash oficial vigente por tipo y nombre de objeto. SHALL representar una alta sin hash previo mediante ausencia de hash anterior, una baja mediante ausencia de hash resultante y la eliminación del hash vigente, y una modificación con ambos hashes. Una resolución SHALL dejar de ser válida cuando cambie su hash base; su historial SHALL conservarse.

#### Scenario: Alta concurrente de objeto sin hash
- **WHEN** dos publicaciones futuras intentan crear el primer hash oficial del mismo objeto
- **THEN** la unicidad SQL permite confirmar como máximo una y la otra requiere nuevo diagnóstico

#### Scenario: Resolución vencida
- **WHEN** el hash oficial vigente deja de coincidir con el hash base de una resolución pendiente
- **THEN** una publicación futura no puede consumir esa resolución sin una nueva validación explícita

### Requirement: Revalidación requerida para publicación futura
Una publicación futura SHALL revalidar dentro de la transacción central todos los hashes relevantes: ausencia para altas y coincidencia con el hash anterior para modificaciones, bajas y resoluciones. La falla de esa revalidación SHALL impedir la confirmación parcial. Este repositorio SHALL probar las restricciones SQL disponibles, sin implementar el servicio ni sus pruebas de concurrencia.

#### Scenario: Hash modificado durante preparación
- **WHEN** el estado oficial de un objeto cambia entre la preparación y la confirmación futura
- **THEN** la publicación futura debe fallar y requerir nuevo diagnóstico sin registrar una migración parcial

### Requirement: Publicación durable y consolidación independiente
El repositorio SHALL registrar cada publicación central confirmada en `DB_PUBLICACIONES_MIGRACIONES` con operación única, script único, origen, autor, fecha UTC y consolidación `PENDIENTE` o `CONSOLIDADA`. SHALL registrar sus auditorías de origen en `DB_PUBLICACIONES_AUDITORIAS`, únicas por operación y auditoría. La ejecución por entorno SHALL conservarse separadamente y la reconciliación SHALL permanecer fuera de alcance.

#### Scenario: Interrupción tras la confirmación central
- **WHEN** se confirma la publicación central y falla la comunicación antes de la consolidación local
- **THEN** permanece una operación durable pendiente que puede identificarse sin crear un segundo script

#### Scenario: Consolidación válida
- **WHEN** la misma operación confirma su consolidación local
- **THEN** el repositorio registra únicamente la transición permitida de `PENDIENTE` a `CONSOLIDADA` sin alterar el contenido oficial

### Requirement: Datos iniciales y administración operacional limitada
El repositorio SHALL sembrar DEV, PROD_A y PROD_B sin cadenas de conexión ni credenciales. SHALL permitir únicamente cambios operacionales documentados —baja lógica de entorno, ejecución por entorno, pendientes, reglas de exclusión y consolidación válida— sin cambiar contenido oficial ni aplicar correcciones automáticas de divergencias.

#### Scenario: Topología inicial
- **WHEN** se completa la instalación
- **THEN** existen los entornos iniciales sin host, puerto, ruta, usuario ni contraseña

#### Scenario: Divergencia no conocida
- **WHEN** un proceso futuro detecta una divergencia no asociada a una migración conocida
- **THEN** informa el diagnóstico y no aplica DDL ni correcciones compensatorias automáticamente

### Requirement: Evolución respaldada del hash oficial
El repositorio SHALL permitir crear, cambiar o eliminar el hash oficial vigente de un objeto sólo cuando la última publicación que lo incluye declara exactamente esa transición. SHALL rechazar cualquier otra transición sin alterar el hash vigente ni el historial.

#### Scenario: Alta publicada
- **WHEN** la última publicación del objeto declara un ALTA y se registra su hash resultante como vigente
- **THEN** el repositorio acepta el hash y lo asocia al script publicado

#### Scenario: Modificación publicada
- **WHEN** la última publicación del objeto declara una MODIFICACION cuyo hash anterior es el vigente y se registra su hash resultante
- **THEN** el hash vigente pasa al resultante y queda asociado al nuevo script

#### Scenario: Baja publicada
- **WHEN** la última publicación del objeto declara una BAJA cuyo hash anterior es el vigente y se elimina el hash
- **THEN** el objeto queda sin hash oficial vigente y su historial de cambios se conserva

#### Scenario: Transición sin respaldo
- **WHEN** se intenta cambiar o eliminar un hash vigente sin publicación que lo respalde, con un hash distinto del declarado o con un script no publicado
- **THEN** el repositorio rechaza la operación y conserva el hash vigente

#### Scenario: Reutilización de una publicación anterior
- **WHEN** se intenta aplicar la transición de una publicación que ya no es la última del objeto
- **THEN** el repositorio rechaza la operación aunque el hash anterior coincida

### Requirement: Sellado de la publicación confirmada
El repositorio SHALL aceptar las auditorías de una publicación únicamente en la transacción que la crea. Una vez confirmada, SHALL rechazar auditorías nuevas aunque siga `PENDIENTE` de consolidación, y SHALL impedir que un detalle entre o salga de un script publicado. El contenido confirmado SHALL ser el que veía la transacción que publica, aunque otras transacciones escriban al mismo tiempo.

#### Scenario: Auditorías junto con la publicación
- **WHEN** una transacción crea la publicación y registra sus auditorías antes de confirmar
- **THEN** el repositorio conserva exactamente las auditorías registradas

#### Scenario: Auditoría posterior a la confirmación
- **WHEN** otra transacción intenta agregar una auditoría a una publicación `PENDIENTE` o `CONSOLIDADA`
- **THEN** el repositorio la rechaza y conserva el conjunto original

#### Scenario: Traslado de un detalle publicado
- **WHEN** se intenta reasignar un detalle desde un script publicado a otro no publicado, o a la inversa
- **THEN** el repositorio rechaza la operación y ambos scripts conservan sus detalles

#### Scenario: Escritura simultánea con la publicación
- **WHEN** una transacción que no ve la publicación, por haber empezado antes o porque aún no se confirmó, intenta cambiar la cabecera o los detalles del script
- **THEN** el repositorio rechaza la escritura y el script publicado conserva su contenido

#### Scenario: Publicación con una escritura en curso
- **WHEN** se publica un script mientras otra transacción tiene cambios sin confirmar en su cabecera o sus detalles
- **THEN** la publicación se rechaza, o espera e incluye esos cambios, pero nunca se confirma con un contenido distinto del que veía

### Requirement: Identidad inequívoca de auditoría de origen
El repositorio SHALL identificar cada auditoría de origen con el mismo valor entero positivo que la identifica en la base cliente. SHALL rechazar valores ausentes, no numéricos, cero o negativos, y una misma auditoría SHALL figurar una sola vez por operación.

#### Scenario: Correspondencia con el cliente
- **WHEN** se publica una auditoría local
- **THEN** su identificador central es igual al local sin conversión textual ambigua

#### Scenario: Variantes del mismo identificador
- **WHEN** se intenta registrar en la misma operación un identificador escrito de otra forma, como `01` o `+1` si ya existe `1`
- **THEN** el repositorio lo reconoce como repetido y lo rechaza

#### Scenario: Identificador inválido
- **WHEN** se recibe un identificador vacío, no numérico, cero o negativo
- **THEN** el repositorio lo rechaza

### Requirement: Identidad canónica de operación central
El repositorio SHALL aceptar como identidad de operación sólo un UUID hexadecimal en minúsculas con formato 8-4-4-4-12. SHALL rechazar otras representaciones sin normalizarlas.

#### Scenario: UUID canónico
- **WHEN** una publicación usa un UUID en minúsculas con el formato exigido
- **THEN** el repositorio la acepta si la operación no existe

#### Scenario: Representación no canónica
- **WHEN** el UUID contiene mayúsculas, caracteres no hexadecimales o guiones en otra posición
- **THEN** el repositorio rechaza la publicación
