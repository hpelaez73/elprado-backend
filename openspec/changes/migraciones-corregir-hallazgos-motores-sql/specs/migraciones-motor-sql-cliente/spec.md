# Spec Delta

## Purpose

Proveer un motor Firebird local autónomo y compatible con el repositorio central para registrar cambios estructurales, preservar historial de migraciones y proteger el despliegue por base.

## ADDED Requirements

### Requirement: Exclusión de auditoría por inventario explícito
El motor SHALL omitir de la auditoría DDL, por ser internos, sólo los objetos que el inventario canónico clasifica como `INTERNO` por tipo y nombre exactos. Un objeto de negocio SHALL auditarse aunque comparta prefijo con el motor, salvo regla de exclusión, descarte o migración controlada.

#### Scenario: Objeto de negocio con prefijo del motor
- **WHEN** se confirma un DDL sobre un objeto de negocio llamado con prefijo `DB_`, `SPDB_`, `EX_` o `DDL_`
- **THEN** se conserva su auditoría y el inventario lo clasifica como objeto de negocio

#### Scenario: Objeto interno
- **WHEN** se confirma un DDL sobre un objeto incluido en el inventario interno
- **THEN** no se registra auditoría de negocio y el inventario lo clasifica `INTERNO`

#### Scenario: Mismo nombre con otro tipo
- **WHEN** un objeto de negocio comparte nombre con uno interno pero es de otro tipo
- **THEN** se audita como objeto de negocio

### Requirement: Cobertura de eventos de auditoría
El motor SHALL auditar los eventos de creación, modificación y eliminación de tablas, vistas, procedimientos, triggers, dominios, excepciones, índices y secuencias, para cada evento que Firebird 3 admita en ese tipo.

#### Scenario: Modificación de cada tipo
- **WHEN** se confirma una modificación admitida de un objeto de negocio de cualquiera de esos tipos
- **THEN** existe una auditoría con evento, tipo, nombre y texto SQL de esa modificación

### Requirement: Entorno local explícito
El motor SHALL instalarse sin entorno definido. SHALL permitir configurarlo una sola vez como `DEV`, `PROD_A` o `PROD_B`, y SHALL impedir que la baseline quede inicializada mientras falte.

#### Scenario: Instalación nueva
- **WHEN** finaliza la instalación
- **THEN** el entorno consta como no definido y la baseline como pendiente

#### Scenario: Configuración válida
- **WHEN** el operador configura un entorno admitido en una base que no lo tiene
- **THEN** la base conserva ese entorno y coincide con uno sembrado en el repositorio central

#### Scenario: Cambio o valor inválido
- **WHEN** se intenta configurar un valor no admitido o distinto del ya definido
- **THEN** el motor rechaza la operación y conserva el valor existente

#### Scenario: Baseline sin entorno
- **WHEN** se intenta marcar inicializada la baseline sin entorno definido
- **THEN** el motor lo rechaza y ningún despliegue puede adquirir el bloqueo

### Requirement: Operación del bloqueo con privilegio mínimo
Un usuario técnico SHALL poder adquirir, consultar, recuperar y liberar el bloqueo con sólo el permiso de ejecución de esos procedimientos. SHALL NOT obtener por ello escritura directa sobre el bloqueo ni su historial. La instalación SHALL NOT crear usuarios ni roles ni conceder esa ejecución a `PUBLIC`.

#### Scenario: Usuario técnico autorizado
- **WHEN** un usuario que sólo tiene permiso de ejecución completa un ciclo de adquisición, consulta, recuperación y liberación
- **THEN** todas las operaciones funcionan y registran su historial

#### Scenario: Escritura directa
- **WHEN** ese mismo usuario intenta escribir directamente en el bloqueo o su historial
- **THEN** el motor rechaza la operación por falta de privilegio

#### Scenario: Usuario sin autorización
- **WHEN** un usuario sin permiso de ejecución invoca un procedimiento de bloqueo
- **THEN** el motor rechaza la operación sin efectos

### Requirement: Identidad canónica de operación local
El motor SHALL aceptar como identidad de operación sólo un UUID hexadecimal en minúsculas con formato 8-4-4-4-12, igual que el repositorio central. SHALL rechazar otras representaciones sin normalizarlas.

#### Scenario: Representación no canónica
- **WHEN** una adquisición, recuperación o migración usa un UUID con mayúsculas, caracteres no hexadecimales o guiones en otra posición
- **THEN** el motor la rechaza sin modificar el bloqueo ni el historial
