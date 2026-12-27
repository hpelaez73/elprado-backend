# Propuesta

## Motivo

La validación integral M55A terminó en **NO-GO** ([informe final](../../../../database/migraciones/tests/validacion-integral/informe-final.md)). El defecto crítico, H06, impide publicar cualquier modificación o baja de un objeto ya publicado. Hay además defectos altos de inmutabilidad, auditoría e identidad que deben resolverse antes de construir la publicación y el ejecutor .NET.

## Cambios

**Repositorio central**

- H06: el hash oficial vigente puede cambiar o eliminarse, sólo cuando lo respalda la última publicación del objeto.
- H01: una publicación confirmada no admite auditorías nuevas ni perder o recibir detalles.
- H04: **BREAKING** el identificador de auditoría de origen pasa de texto libre a entero positivo.

**Motor cliente**

- H02: la auditoría DDL omite sólo los objetos internos del inventario explícito, no todo lo que comparte prefijo.
- H12: **BREAKING** la instalación ya no asume `DEV`; el entorno se configura expresamente y es requisito para inicializar la baseline.
- H10: los procedimientos de bloqueo reciben los privilegios que necesitan, para que un usuario técnico opere sólo con `EXECUTE`.

**Ambos**

- H11: **BREAKING** el UUID de operación se acepta sólo en su forma canónica en minúsculas.

**Entorno de prueba**

- H13: reinstalar las bases M55A con el código corregido, previa autorización expresa, y repetir la validación. Se completa la cobertura de auditoría de `ALTER`, que sólo estaba probada para tablas.

**Fuera de alcance:** servicio de publicación, ejecutor .NET, reconciliación, flujo real de baseline, creación de usuarios o roles, y diagnóstico de la corrupción H08.

## Capacidades

### Nuevas capacidades

- `migraciones-motor-sql-cliente`: aún no existe en `openspec/specs/` porque su change original está completo pero sin archivar. Este change le agrega requisitos de auditoría, entorno, privilegios e identidad.

### Capacidades modificadas

- `migraciones-motor-sql-repositorio`: agrega requisitos sobre evolución del hash oficial, sellado de publicaciones e identidad de auditorías y operaciones.

## Impacto

- **Código SQL:** `database/migraciones/repository/` y `database/migraciones/client/`.
- **Pruebas:** `integridad.sql`, `client-suite.sql`, scripts de bloqueo, harness M55A y `MetadatosFirebirdTests`.
- **API y Agent:** sin cambios; ningún código productivo .NET consume hoy estas tablas.
- **Instalaciones existentes:** los instaladores son de una sola ejecución y no se entrega un script de actualización. Se asume que los motores sólo están instalados en bases de prueba; si no es así, hay que ampliar el alcance antes de implementar.
- **Riesgo principal:** relajar el trigger del hash oficial más de lo necesario. Se mitiga con pruebas negativas por cada transición no respaldada.
