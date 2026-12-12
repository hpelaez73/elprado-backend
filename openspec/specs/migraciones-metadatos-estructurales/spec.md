# Especificación de migraciones: metadatos estructurales

## Purpose

Proveer extracción y representación estructural reproducible de objetos Firebird para calcular hashes compatibles y detectar diferencias reales entre bases cliente.

## Requirements

### Requirement: Inventario explícito de objetos
El sistema SHALL enumerar objetos de negocio compatibles y distinguir exclusiones, objetos internos y tipos no soportados. Un objeto de negocio no soportado SHALL producir un diagnóstico explícito, no una omisión silenciosa ni un hash válido.

#### Scenario: Objetos internos y exclusiones
- **WHEN** se inventaría una base con dominios implícitos, índices de constraints, secuencias identity, objetos del motor y reglas locales
- **THEN** se clasifican según su naturaleza y las reglas documentadas sin confundirlos con objetos de negocio independientes

#### Scenario: Tipo de negocio no soportado
- **WHEN** se detecta un objeto de negocio que la versión canónica no soporta
- **THEN** se informa su identidad y la falta de soporte sin certificar una comparación completa

### Requirement: Extracción por elementos
El sistema SHALL exponer procedimientos seleccionables Firebird 3/Dialect 3 que permitan enumerar objetos y obtener, por tipo y nombre, sus elementos estructurales como filas con `SECCION`, `CLAVE`, `PROPIEDAD` y `VALOR`.

#### Scenario: Objeto existente
- **WHEN** se solicita un objeto soportado existente
- **THEN** se devuelven sus elementos de forma completa y ordenada con los cuatro componentes

#### Scenario: Objeto ausente
- **WHEN** se solicita un objeto inexistente o eliminado
- **THEN** se informa su ausencia y no se produce un hash estructural ficticio

### Requirement: Canonicalización inequívoca y versionada
La representación SHALL especificar los cuatro componentes, su orden y delimitación, codificación UTF-8, escapes y versión. SHALL distinguir NULL, ausencia y cadena vacía, y normalizar CRLF y CR a LF sin otras transformaciones que borren diferencias semánticas de SQL.

#### Scenario: Valores diferentes
- **WHEN** un elemento contiene NULL, ausencia, cadena vacía o el texto literal de una marca reservada
- **THEN** cada caso produce bytes canónicos diferentes

#### Scenario: Finales de línea equivalentes
- **WHEN** dos fuentes difieren únicamente por CRLF, CR o LF
- **THEN** su representación canónica es idéntica

### Requirement: Independencia de artefactos físicos
La representación SHALL depender de la estructura lógica y no de identificadores internos, dominios implícitos, orden accidental, estadísticas de índices, valores corrientes de secuencias ni datos de negocio. SHALL preservar nombres explícitos con significado estructural.

#### Scenario: Bases equivalentes independientes
- **WHEN** dos bases creadas independientemente tienen estructura equivalente y distintos identificadores internos o nombres generados
- **THEN** sus objetos correspondientes producen la misma representación canónica

#### Scenario: Cambio estructural relevante
- **WHEN** cambia una propiedad estructural soportada
- **THEN** cambia la representación canónica del objeto afectado

### Requirement: Cobertura estructural
El sistema SHALL cubrir excepciones, secuencias, dominios, triggers, índices, vistas, procedimientos y parámetros, tablas, columnas y constraints, incluidas PK, FK, UNIQUE y CHECK. SHALL representar atributos de tipo, default, nulabilidad, charset, collation, expresiones y columnas calculadas cuando correspondan.

#### Scenario: Clave compuesta o índice de expresión
- **WHEN** se extrae un objeto con una clave compuesta o índice por expresión
- **THEN** se conserva el orden de sus componentes o la expresión completa y se detectan sus cambios relevantes

### Requirement: Hash estructural compatible
El hash SHALL calcularse fuera de Firebird mediante .NET como SHA-256 sobre los bytes canónicos UTF-8 y expresarse como 64 caracteres hexadecimales ASCII minúsculos. No SHALL requerir UDF ni cambiar el contrato central.

#### Scenario: Comparación y rollback
- **WHEN** se compara la misma estructura entre fixtures independientes o restauradas, o se revierte un cambio estructural
- **THEN** los hashes correspondientes coinciden y la ausencia posterior a DROP se representa como hash NULL
