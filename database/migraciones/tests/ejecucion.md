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
