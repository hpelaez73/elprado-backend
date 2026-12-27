# Diseño

## Contexto

La motivación está en [proposal.md](proposal.md) y la reproducción de cada defecto en [hallazgos.md](../../../../database/migraciones/tests/validacion-integral/hallazgos.md). Condicionan el diseño:

- Los instaladores usan `CREATE` y son de una sola ejecución.
- Ningún código productivo .NET usa estas tablas; sólo las consumen las suites SQL, los harness M55A y `MetadatosFirebirdTests`.
- La especificación cliente prohíbe crear usuarios y roles.
- La documentación de metadatos ya establece que un prefijo compartido no convierte un objeto en interno; el trigger de auditoría contradice esa regla.

## Objetivos / no objetivos

**Objetivos:**

- Hacer cumplir las reglas en la base, sin depender del futuro servicio.
- Mantener la inmutabilidad del contenido histórico al permitir que evolucione el hash vigente.

**No objetivos:**

- Garantizar por SQL que toda publicación actualice su hash. Firebird no ofrece restricciones diferidas; esa revalidación sigue siendo del servicio de publicación.
- Impedir que una misma auditoría local aparezca en dos operaciones centrales. Ya lo evita el cliente con `UQ_DB_MIG_AUD_ORIGEN`.
- Proteger contra el propietario o SYSDBA, que pueden desactivar triggers.

## Decisiones

### D1. Hash vigente respaldado por la última publicación (H06)

`BIUD_DB_HASHES_OBJETOS` pasa a validar INSERT, UPDATE y DELETE. Busca el detalle del objeto en la publicación con mayor `COD_PUBLICACION` y exige:

| Operación | Tipo de cambio | Condición |
|---|---|---|
| INSERT | `ALTA` | Hash nuevo = resultante; `COD_SCRIPT` = el del detalle |
| UPDATE | `MODIFICACION` | Hash previo = anterior; hash nuevo = resultante; `COD_SCRIPT` = el del detalle; mismo tipo y nombre |
| DELETE | `BAJA` | Hash previo = anterior |

Orden obligatorio dentro de la transacción: script, detalles, publicación, auditorías y, por último, hash vigente.

Se exige la *última* publicación, y no sólo una coherente, para impedir que se reaplique una vieja cuando el hash vuelve a un valor anterior (v1 → v2 → v1).

Alternativas descartadas: quitar el trigger, que deja el hash sin protección; y un procedimiento único de publicación, que adelantaría el servicio.

### D2. Sellado por transacción (H01)

- `DB_PUBLICACIONES_MIGRACIONES` incorpora la transacción de creación, asignada por un trigger BEFORE INSERT con `CURRENT_TRANSACTION` sin aceptar un valor externo. `BIU_DB_PUBLICACIONES` impide cambiarla.
- `BI_DB_PUBLICACIONES_AUD` exige la misma transacción y estado `PENDIENTE`, además del control actual de UUID.
- `BIUD_DB_SCRIPTS_MIG_OBJ` comprueba `OLD.COD_SCRIPT` y `NEW.COD_SCRIPT` por separado.

- `BI_DB_PUBLICACIONES` y `BIUD_DB_SCRIPTS_MIG_OBJ` bloquean la fila del script con `WITH LOCK` antes de comprobar (H14). Sin ese bloqueo, una transacción que no ve la publicación, por ser anterior o por no estar confirmada, podía modificar el script publicado. La cabecera no necesita otro bloqueo, porque su UPDATE o DELETE ya compite por la misma fila.

Consecuencia: las escrituras simultáneas de detalles de un mismo script se serializan. Según el aislamiento, quien llega segundo espera o recibe SQLSTATE 40001 y debe reintentar con una transacción nueva.

Comprobar sólo el estado no alcanza: entre la confirmación central y la consolidación la publicación sigue `PENDIENTE`, y el contrato la considera oficial desde la confirmación.

### D3. Auditoría de origen entera (H04)

`ID_AUDITORIA_ORIGEN` pasa a `INTEGER NOT NULL` con CHECK mayor que cero, igual que `COD_AUDITORIA` en el cliente. Se verificó en Firebird 3.0.10 que `01`, `+1` y ` 1` se convierten a `1`, por lo que chocan con la unicidad, y que vacío y `abc` producen error de conversión.

Reemplaza la decisión de `VARCHAR(128)` del change original del repositorio. Alternativa descartada: texto con CHECK de formato, que conserva dos representaciones del mismo dato.

### D4. UUID canónico (H11)

`DM_UUID_OPERACION` y `DM_MIG_UUID_OPERACION` usan el mismo patrón en minúsculas, verificado en Firebird 3.0.10:

`[0-9a-f]{8}\-[0-9a-f]{4}\-[0-9a-f]{4}\-[0-9a-f]{4}\-[0-9a-f]{12}` con `ESCAPE '\'`

Se rechaza en lugar de normalizar para que el error aparezca en el emisor. `Guid.ToString()` de .NET ya produce esta forma. El dominio cliente sigue admitiendo NULL, porque el bloqueo libre no tiene operación.

### D5. Un único inventario interno (H02)

La lista de objetos internos se extrae de `SPDB_LISTAR_OBJETOS_CANONICOS` a un procedimiento nuevo, `SPDB_ES_OBJETO_INTERNO`, que recibe tipo y nombre. Lo usan el listado y `DDL_AUDITAR_DB`, que deja de comparar prefijos. Los procedimientos nuevos de este change se agregan a la lista.

Alternativa descartada: clasificar como internos todos los prefijos, porque dejaría cambios de negocio sin auditar ni canonicalizar.

### D6. Entorno explícito (H12)

- `seed.sql` deja `ENTORNO` en NULL y la columna admite NULL.
- Un CHECK impide `INICIALIZADA` sin entorno. Como la adquisición ya exige baseline inicializada, el bloqueo queda protegido sin cambiarla.
- `SPDB_CONFIGURAR_ENTORNO` asigna el valor una sola vez; repetir el mismo valor no tiene efecto.

Alternativa descartada: un instalador por entorno, que `isql` no permite parametrizar y obligaría a mantener tres archivos.

### D7. Privilegios a los procedimientos (H10)

Un `grants.sql` del cliente concede a cada procedimiento de bloqueo sólo las tablas que usa y `USAGE` de las excepciones que lanza. M55A-24 comprobó este modelo para adquirir, recuperar y liberar. El permiso `EXECUTE` al usuario técnico queda como paso documentado del operador, porque la instalación no conoce a ese usuario. Así el diseño sirve tanto si el ejecutor usa SYSDBA como un usuario técnico.

Falta comprobar si `DDL_AUDITAR_DB` bloquea el DDL de un usuario que no es propietario, por no tener permiso de INSERT sobre la auditoría. Si ocurre, se conceden al trigger los permisos que necesita. Si Firebird no lo admite en triggers de base, se detiene la tarea y se revisa el diseño.

**Resultado (tarea 3.7):** en Firebird 3.0.10 el DDL de un usuario no propietario se confirma y queda auditado con su nombre, sin conceder nada al trigger ni dar al usuario acceso a la auditoría. No se agregan concesiones.

### D8. Validación

Los harness M55A se conservan como regresión. Se ajustan sólo donde cambia el contrato: orden publicación-hash, identificador entero y entorno configurado. No se debilita ninguna comprobación que hoy falla.

M55A-28 confirma una única publicación de prueba y la reutiliza, porque una auditoría posterior sólo puede probarse contra una publicación visible desde otra transacción.

## Riesgos / compensaciones

- [Un hash inicial sin publicación queda rechazado por D1] → toda carga inicial debe entrar como ALTA publicada; se documenta en el README.
- [Los números de transacción se reinician al restaurar un backup y podrían coincidir] → se exige también estado `PENDIENTE`; la probabilidad residual se acepta y documenta.
- [`COD_PUBLICACION` admite valores manuales] → el servicio no debe asignarlo; un valor manual menor sólo produce un rechazo.
- [El trigger de auditoría pasa a llamar a un procedimiento en cada DDL] → costo despreciable; un error en él impediría todo DDL, por lo que se prueba cada tipo.
- [Los nombres del inventario interno se desactualizan] → una prueba compara la lista con los objetos creados por el instalador.
- [Recrear bases de prueba destruye evidencia] → se conserva una copia de cada FDB y se pide autorización.

## Plan de migración

1. Corregir y probar en bases auxiliares nuevas bajo `database/`.
2. Con autorización expresa, renombrar las cuatro FDB M55A como respaldo y recrearlas con el código corregido.
3. Repetir la validación y emitir una nueva decisión.

Para revertir se restauran los respaldos y el commit anterior. No hay datos productivos que migrar, según la suposición registrada en la propuesta.

**Confirmación (tarea 1.1, 2026-12-27):** el solicitante confirmó que los motores sólo están instalados en bases de prueba; no se requiere script de actualización.
