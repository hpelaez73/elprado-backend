# Propuesta

## Motivo

La extracción y canonicalización de metadatos Firebird requieren decisiones y pruebas independientes antes de que el motor cliente pueda utilizar hashes estructurales confiables. El borrador existente aún no cubre todos los tipos ni demuestra determinismo entre bases creadas independientemente.

## Cambios

- Completar y verificar la enumeración y extracción mediante `SPDB_LISTAR_OBJETOS_CANONICOS` y `SPDB_ELEMENTOS_OBJETO`.
- Definir una representación canónica versionada, inequívoca y compatible con SHA-256 calculado en .NET fuera de Firebird.
- Evaluar la herramienta auxiliar existente y probar por tipo de objeto en Firebird 3.0.10, con bases descartables independientes y restauradas.
- Integrar los procedimientos terminados en la instalación cliente existente, sin duplicar su mantenimiento entre changes.

## Capacidades

### Nuevas capacidades

- `migraciones-metadatos-estructurales`: enumeración, extracción canónica y verificación estructural reproducible de metadatos Firebird.

### Capacidades modificadas

- Ninguna.

## Impacto

Este change es propietario de los dos procedimientos, `canonicalizacion.md` y las pruebas de extracción y SHA-256. Reutiliza el borrador en `database/migraciones/client/procedures.sql` y usa `SPDB_CREAR_HASH_OBJETO` del repositorio FirebirdMigraciones como referencia, sin adoptar su hash no SHA-256. `migraciones-motor-sql-cliente` depende de su finalización y conserva la instalación, auditoría, bloqueo e historial. No se modifica el contrato central ni se implementan servicios funcionales del Agent; un proyecto .NET nuevo requiere justificación y aprobación.
