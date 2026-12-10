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
