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
