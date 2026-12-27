# Tareas

## 1. Preparación

- [x] 1.1 Confirmar con el solicitante que los motores sólo están instalados en bases de prueba; registrar la respuesta en `design.md`. Si no es así, detenerse y ampliar el alcance.
- [x] 1.2 Agregar un script que cree una base auxiliar nueva bajo `database/`, instale el motor central o cliente y rechace archivos existentes; verificar que ambas instalaciones terminan con `isql -b` sin errores.

## 2. Repositorio central

- [x] 2.1 H11: exigir el UUID canónico en `DM_UUID_OPERACION` de `repository/domains.sql`; verificar en `integridad.sql` que se acepta la forma en minúsculas y se rechazan mayúsculas, no hexadecimales y guiones desplazados.
- [x] 2.2 H04: cambiar `DB_PUBLICACIONES_AUDITORIAS.ID_AUDITORIA_ORIGEN` a entero positivo en `repository/schema.sql`; verificar en `integridad.sql` el rechazo de repetidos, `01`, vacío, `abc`, 0 y negativos.
- [x] 2.3 H01: comprobar OLD y NEW en `BIUD_DB_SCRIPTS_MIG_OBJ`; verificar en `integridad.sql` el rechazo del traslado de un detalle en ambos sentidos.
- [x] 2.4 H01: registrar la transacción de creación de la publicación y exigirla, con estado `PENDIENTE`, en `BI_DB_PUBLICACIONES_AUD`; verificar que se aceptan auditorías en la misma transacción y se rechazan desde otra, tanto `PENDIENTE` como `CONSOLIDADA`.
- [x] 2.5 H06: reemplazar `BIUD_DB_HASHES_OBJETOS` según D1; verificar en `integridad.sql` ALTA, MODIFICACION y BAJA válidas.
- [x] 2.6 H06: agregar negativos de script no publicado, hash distinto del declarado, cambio de tipo o nombre, y reutilización de una publicación anterior en la secuencia v1 → v2 → v1; verificar que el hash vigente no cambia.
- [x] 2.7 Actualizar `database/migraciones/README.md` con el orden de publicación, la carga inicial como ALTA publicada, el tipo de auditoría y el UUID canónico; verificar que `suite.sql` termina en una base auxiliar vacía.
- [x] 2.8 H14: bloquear la fila del script al publicar y al escribir detalles; verificar con `M55A-Concurrencia` en ambos órdenes, con aislamientos SNAPSHOT y READ COMMITTED, y que falla contra el motor anterior.

## 3. Motor cliente

- [x] 3.1 H11: exigir el UUID canónico en `DM_MIG_UUID_OPERACION` de `client/domains.sql`, conservando NULL; verificar en `client-suite.sql` rechazos sin efectos y bloqueo libre válido.
- [x] 3.2 H02: crear `SPDB_ES_OBJETO_INTERNO` y usarlo en `SPDB_LISTAR_OBJETOS_CANONICOS`; verificar que `MetadatosFirebirdTests` mantiene los 25 hashes y su clasificación.
- [x] 3.3 H02: reemplazar la comparación por prefijos de `DDL_AUDITAR_DB` por ese procedimiento; verificar que se auditan objetos de negocio con los cuatro prefijos y con un nombre interno de otro tipo.
- [x] 3.4 Agregar una prueba que compare la lista interna con los objetos que crea `install.sql`; verificar que falla si se quita un nombre de la lista.
- [x] 3.5 H12: dejar `ENTORNO` sin definir en `client/seed.sql`, exigirlo para `INICIALIZADA` y crear `SPDB_CONFIGURAR_ENTORNO`; verificar valor válido, repetido, distinto, inválido y baseline sin entorno.
- [x] 3.6 H10: crear `client/grants.sql` con los privilegios mínimos por procedimiento e incluirlo en `install.sql`; verificar con un usuario que sólo tiene EXECUTE el ciclo completo, incluida la consulta, y el rechazo de escritura directa.
- [x] 3.7 H10: comprobar un DDL de negocio ejecutado por un usuario no propietario con permiso de crear tablas; verificar que se confirma y queda auditado, concediendo permisos al trigger si hace falta. Detenerse si Firebird no lo admite.
- [x] 3.8 Actualizar `client-suite.sql`, `client-bloqueo-*.sql`, `client-rollback-transaccion.sql` y `cliente-integracion.sql` para configurar el entorno; verificar que todos terminan con `isql -b` en una base auxiliar.
- [x] 3.9 Actualizar `client/README.md`, `contrato-central.md` e `inventario-metadatos.md` con la configuración de entorno, el GRANT del operador y el criterio de auditoría; verificar los comandos documentados en una base auxiliar.

## 4. Harness de validación

- [x] 4.1 Ampliar `M55A-12-auditoria-ddl.sql` con aserciones de `CREATE`, `ALTER` y `DROP` para los ocho tipos; verificar que falla si falta un evento.
- [x] 4.2 Actualizar `M55A-14-exclusiones.sql` para exigir la auditoría de objetos de negocio con prefijo; verificar que falla contra el motor anterior y pasa con el corregido.
- [x] 4.3 Actualizar `M55A-Ronda3` para usar las concesiones instaladas y `M55A-19-preparar-baseline.sql` para configurar el entorno; verificar 8/8 PASS.
- [x] 4.4 Actualizar `M55A-Ronda4` con el orden de publicación, el identificador entero, la auditoría posterior desde otra transacción y la reutilización de publicación; verificar 4/4 PASS sin eliminar comprobaciones que hoy fallan.

## 5. Revalidación M55A

- [x] 5.1 H13: solicitar autorización expresa para recrear `MIG_REPOSITORIO`, `MIG_DEV`, `MIG_PROD_A` y `MIG_PROD_B`; no continuar sin ella.
- [x] 5.2 Respaldar y recrear las cuatro bases, instalar los motores y configurar `DEV`, `PROD_A` y `PROD_B`; verificar desde una conexión nueva entorno, dominios y privilegios.
- [x] 5.3 Repetir M55A-01, 02, 06, 08, 12, 14, 18 y 24, y las Rondas 3 y 4 completas; verificar que no queda ningún FAIL.
- [x] 5.4 Actualizar matriz, resultados y hallazgos conservando el NO-GO original, y emitir una nueva decisión; verificar que cada hallazgo corregido enlaza su evidencia y que H08 sigue declarado como riesgo abierto.
- [x] 5.5 H14: con autorización, respaldar y recrear `MIG_REPOSITORIO`; repetir M55A-01, 06 y 08 y las Rondas 3 y 4.

## Seguimiento del workflow

- Archivar `migraciones-motor-sql-cliente` antes que este change, para que la especificación base exista.
- No archivar este change hasta recibir aprobación expresa de la nueva decisión.
