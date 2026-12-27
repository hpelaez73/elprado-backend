# Ejecución de pruebas

## Procedimiento

En una base Firebird 3/Dialect 3 descartable, con `isql` y `UTF8`:

```text
isql -user SYSDBA -password <clave> localhost:<puerto>/<base-descartable>.fdb
SQL> INPUT database/migraciones/tests/suite.sql;
```

Las comprobaciones instalan el repositorio, esperan tres semillas, ausencia de
tablas `DB_SEMI_*`, y verifican los `CHECK` de `ALTA`/`MODIFICACION`/`BAJA`, las
unicidades de objeto, hash, ejecución, publicación y auditoría, la inmutabilidad
del contenido y la única transición de consolidación permitida. También se inspecciona `RDB$RELATIONS`,
`RDB$EXCEPTIONS`, `RDB$GENERATORS` y `RDB$FIELDS` para confirmar que no se creó
un objeto con prefijo JK3 o un generador heredado.

## Resultado de esta implementación

Ejecutado correctamente el 5 de diciembre de 2026 sobre Firebird 3/Dialect 3 en
una base nueva descartable. `suite.sql` instaló el repositorio y ejecutó todas las
aserciones de integridad sin errores; una segunda ejecución de `seed.sql` conservó
exactamente tres entornos.
La consulta al catálogo devolvió `DML_PUBLICO = 0` para las tablas `DB_*`.

Se creó un usuario temporal sin privilegios, se intentó modificar una cabecera y
Firebird rechazó la operación con SQLSTATE 28000. El usuario se eliminó luego.
Las pruebas negativas están aisladas antes de publicar su script de prueba cuando
se valida un `CHECK` o `UNIQUE`; las pruebas de inmutabilidad se hacen después de
la publicación para confirmar que el trigger correspondiente las rechaza.

## Integración de metadatos estructurales

El 9 de diciembre de 2026, en Firebird `WI-V3.0.10.33601`, se crearon
bases ISO8859_1 descartables separadas para cliente y repositorio. Desde este
directorio se ejecutaron `client-baseline.sql`, `client-data.sql`,
`../client/install.sql`, `inventario-canonico.sql` y
`cliente-integracion.sql` en la base cliente, y `suite.sql` en la del
repositorio. Se usó `isql -b -ch UTF8`; ambas suites activan `SET BAIL ON`.
La instalación incluye cada procedimiento canónico una vez. El cliente
conservó `ESTADO_BASELINE = PENDIENTE` y `DDL_AUDITAR_DB` activo.

Se compararon con otra base de baseline recién creada las salidas de
`SHOW TABLE` para las cuatro tablas de negocio, `SHOW VIEW`, `SHOW PROCEDURE`
para ambos procedimientos y agregados de datos de clientes, contratos y
detalles: las 127 líneas coincidieron. La suite del repositorio pasó; los
avisos de `REVOKE` indican que esos privilegios ya no estaban concedidos a
PUBLIC. Las pruebas y bases utilizadas no contienen credenciales.

## Bloqueo, historial y auditoría del motor

El 12 de diciembre de 2026 se ejecutó una fixture ISO8859_1 nueva con
Firebird `3.0.10` (`WI-V3.0.10.33601`) mediante `isql -b -ch UTF8`. La
instalación y `client-suite.sql` finalizaron sin errores: la suite verificó
baseline pendiente, ausencia de staging/JK3, integridad referencial,
inmutabilidad del historial y auditorías `CREATE`, `ALTER` y `DROP` con
`OPENSPEC_CHANGE`, exclusión, migración controlada y rollback.

En dos conexiones `isql` separadas, la primera adquisición confirmó el
bloqueo y la segunda recibió `EX_MIG_BLOQUEO_ACTIVO`. Un rollback posterior
de DDL, auditoría e historial conservó el bloqueo confirmado. La recuperación
sin evidencia fue rechazada sin modificar el bloqueo ni insertar historial;
la recuperación con identidad anterior/nueva, propietario, autor, motivo y
evidencia produjo exactamente un evento `RECUPERACION`. El catálogo de
privilegios devolvió `EJECUCION_PUBLICA = 0` para
`SPDB_RECUPERAR_BLOQUEO_DEPLOY`.

## Corrección de hallazgos M55A

El 27 de diciembre de 2026, en Firebird `3.0.10` y bases ISO8859_1 nuevas creadas con
`New-MotorAuxiliar.ps1` (página 4096), terminaron sin errores con `isql -b`:
`suite.sql`, `client-suite.sql`, los tres `client-privilegios-*.sql`,
`client-inventario-interno.sql`, los scripts de bloqueo, `inventario-canonico.sql` y
`cliente-integracion.sql`. `client-bloqueo-conflicto.sql` falló por
`EX_MIG_BLOQUEO_ACTIVO`, como corresponde.

Para comprobar que las pruebas detectan los defectos se retiró, de a una y en copias
temporales, cada regla corregida: 11 variantes del motor central y 12 del cliente. Todas
hicieron fallar la prueba correspondiente. `M55A-14-exclusiones.sql` también falla contra
el motor cliente anterior.

La escritura simultánea con la publicación (H14) se prueba con
`validacion-integral/M55A-Concurrencia`: 90 casos que combinan cinco aislamientos, seis
escrituras y tres órdenes. El motor sin bloqueo de fila cumplió 42; el corregido, 90.
Quitar cada parte del bloqueo por separado (cuatro variantes) hizo fallar la prueba.

`MetadatosFirebirdTests` conservó los 25 hashes documentados en
[resultados-metadatos.md](resultados-metadatos.md).
