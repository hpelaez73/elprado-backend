# Spec Delta

## Purpose

Proveer un repositorio Firebird central autónomo para migraciones que conserve sus metadatos, integridad y contratos distribuidos sin dependencias funcionales de JK3.

## ADDED Requirements

### Requirement: Repositorio central instalable y autónomo
El repositorio SHALL disponer de un conjunto versionado de scripts de instalación, autónomo de JK3 y ejecutable en una base Firebird nueva. SHALL crear dominios, excepciones, tablas, restricciones, secuencias, procedimientos y datos iniciales en el orden documentado, sin credenciales ni ejecución automática al iniciar la API.

#### Scenario: Instalación en una base nueva
- **WHEN** un administrador ejecuta el instalador documentado contra una base Firebird vacía compatible
- **THEN** se crea el motor del repositorio sin requerir tablas, procedimientos, generadores ni datos de JK3

#### Scenario: Inicio de la API
- **WHEN** la API de Migraciones inicia
- **THEN** no ejecuta automáticamente scripts de instalación ni modifica el esquema del repositorio

### Requirement: Catálogo oficial e inmutable de una migración publicada
El repositorio SHALL conservar para cada migración publicada un identificador único, origen, identidad autenticada de la API, OpenSpec Change opcional, sentencias ordenadas, objetos afectados, hashes oficiales resultantes y resoluciones de conflicto utilizadas. Una vez confirmada, su composición SHALL ser inmutable.

#### Scenario: Publicación confirmada
- **WHEN** un futuro caso de uso confirma una publicación válida dentro de una transacción
- **THEN** persiste íntegramente la cabecera, sus sentencias en orden, objetos, hashes y resoluciones de esa publicación

#### Scenario: Intento de alterar una migración confirmada
- **WHEN** un consumidor intenta modificar la composición de una migración ya confirmada
- **THEN** el repositorio rechaza la modificación y preserva el contenido originalmente auditado

### Requirement: Integridad de hashes y conflictos
El repositorio SHALL mantener un único hash oficial por tipo y nombre de objeto, registrar resoluciones de conflicto vinculables a una migración y exigir que la confirmación revalide todos los hashes relevantes contra el estado oficial vigente, no sólo los objetos con conflicto declarado.

#### Scenario: Hash modificado durante la preparación
- **WHEN** un hash oficial relevante cambia entre la preparación y la confirmación de una publicación
- **THEN** la confirmación falla sin persistir una migración parcial y requiere un nuevo diagnóstico explícito

#### Scenario: Resolución utilizada
- **WHEN** una publicación incorpora una resolución válida de conflicto
- **THEN** queda vinculada duraderamente a la migración confirmada y conserva el hash oficial sobre el que fue declarada

### Requirement: Trazabilidad por entorno y reconciliación distribuida
El repositorio SHALL identificar los entornos sin almacenar cadenas de conexión, conservar el historial de migraciones aplicadas y los cambios pendientes por entorno, y representar duraderamente cada publicación central confirmada con su origen, auditorías locales incluidas, estado de consolidación y resultado para permitir su reconciliación posterior.

#### Scenario: Desconexión después de la publicación central
- **WHEN** la publicación central se confirma y se interrumpe la comunicación antes de registrar la consolidación local
- **THEN** el repositorio conserva información suficiente para que un proceso posterior identifique y reconcilie la operación sin duplicar la publicación

#### Scenario: Entornos iniciales
- **WHEN** se instala el repositorio para la topología definida
- **THEN** los entornos DEV, PROD_A y PROD_B pueden registrarse sin almacenar host, ruta, puerto, usuario ni contraseña

### Requirement: Contratos compatibles con el motor cliente
El repositorio SHALL publicar metadatos compatibles para el futuro motor cliente: identificadores de scripts y entornos, tipo y nombre de objeto, hash, orden de ejecución, identificadores de auditoría, versión del motor cliente, reglas de exclusión y OpenSpec Change. SHALL conservar los tipos del motor original cuando no entren en conflicto con la autonomía de ElPrado.

#### Scenario: Consulta de migración pendiente
- **WHEN** un futuro Agent solicita los metadatos de una migración pendiente para su base local
- **THEN** recibe identificadores, orden y representación de hash coherentes con los que el motor cliente debe registrar

#### Scenario: Regla de exclusión
- **WHEN** el repositorio distribuye una regla de exclusión registrada
- **THEN** conserva tipo de objeto opcional, patrón y modalidad de coincidencia sin depender de catálogos JK3

### Requirement: Exclusión de capacidades heredadas
El repositorio SHALL excluir tablas de staging, usuarios y roles del motor original, clasificación por sistemas, procesos o empresas JK3, prerrequisitos y referencias transitivas a objetos JK3. La identidad histórica SHALL provenir de la autenticación de la API y las divergencias inesperadas SHALL requerir diagnóstico explícito, sin corrección automática durante despliegues.

#### Scenario: Dependencia heredada ausente
- **WHEN** se instala o usa el repositorio adaptado sin el esquema JK3
- **THEN** no intenta invocar ni consultar objetos externos de JK3

#### Scenario: Divergencia inesperada
- **WHEN** la validación detecta una divergencia que no corresponde a una migración conocida
- **THEN** informa el diagnóstico y no aplica automáticamente DDL ni correcciones compensatorias
