# Fixtures de bases cliente

Estos scripts crean una baseline de negocio minima y ficticia para las tres
bases cliente de prueba: `MIG_DEV`, `MIG_PROD_A` y `MIG_PROD_B`. No contienen
objetos `DB_*`, procedimientos `SPDB_*`, datos del ERP ni el motor cliente de
migraciones.

Los scripts se escribieron para Firebird 3.0, SQL Dialect 3 y charset
predeterminado `ISO8859_1`. Ejecute cada comando desde un entorno de prueba
descartable. Las variables `FB_USER` y `FB_PASSWORD` deben estar definidas por
el operador; no se almacenan credenciales en este repositorio.

## Crear e instalar dos bases independientes

En PowerShell, cree dos bases vacias con el charset y dialecto requeridos.
Firebird toma las credenciales de las variables de entorno
`ISC_USER` e `ISC_PASSWORD`; asi el DDL no contiene credenciales:

```powershell
$env:ISC_USER = $env:FB_USER
$env:ISC_PASSWORD = $env:FB_PASSWORD
isql
SQL> CREATE DATABASE 'localhost:D:\Firebird\data\MIG_DEV.fdb'
CON> PAGE_SIZE 8192 DEFAULT CHARACTER SET ISO8859_1;
SQL> QUIT;
```

Repita la creacion para `MIG_PROD_A.fdb`. Para que sus identificadores fisicos
no sigan la misma secuencia que `MIG_DEV`, cree y elimine un objeto descartable
en `MIG_PROD_A` antes de instalar su baseline:

```powershell
isql -user $env:FB_USER -password $env:FB_PASSWORD localhost:D:\Firebird\data\MIG_PROD_A.fdb
SQL> CREATE TABLE Z_TMP_IDENTIFICADOR (ID INTEGER);
SQL> DROP TABLE Z_TMP_IDENTIFICADOR;
SQL> COMMIT;
SQL> QUIT;
```

Instale baseline y datos en ambas bases, desde este directorio:

```powershell
isql -user $env:FB_USER -password $env:FB_PASSWORD `
  localhost:D:\Firebird\data\MIG_DEV.fdb -i client-baseline.sql
isql -user $env:FB_USER -password $env:FB_PASSWORD `
  localhost:D:\Firebird\data\MIG_DEV.fdb -i client-data.sql
isql -user $env:FB_USER -password $env:FB_PASSWORD `
  localhost:D:\Firebird\data\MIG_PROD_A.fdb -i client-baseline.sql
isql -user $env:FB_USER -password $env:FB_PASSWORD `
  localhost:D:\Firebird\data\MIG_PROD_A.fdb -i client-data.sql
```

La baseline contiene dominios, secuencias, tablas relacionadas, restricciones,
indices, una excepcion, trigger, vista y dos procedimientos. `client-data.sql`
inserta un conjunto reducido coherente y recalcula el total del contrato.

## Backup y restauracion de la tercera base

Genere un backup de `MIG_DEV` ya instalada y restaurelo como `MIG_PROD_B`.
Ajuste las rutas locales sin versionar los archivos resultantes.

```powershell
gbak -b -user $env:FB_USER -password $env:FB_PASSWORD `
  localhost:D:\Firebird\data\MIG_DEV.fdb D:\Firebird\backups\mig-client-baseline.fbk
gbak -c -user $env:FB_USER -password $env:FB_PASSWORD `
  D:\Firebird\backups\mig-client-baseline.fbk localhost:D:\Firebird\data\MIG_PROD_B.fdb
```

Las dos primeras bases se crean de manera independiente y `MIG_PROD_B` se
restaura desde el backup de `MIG_DEV`. No ejecute estos comandos contra
produccion.

## Verificar igualdad estructural

Exporte los metadatos de cada base y compare los archivos. `MIG_DEV` y
`MIG_PROD_B` provienen del mismo backup; `MIG_PROD_A` tiene la misma estructura
logica, aunque sus identificadores fisicos pueden diferir por el objeto temporal
creado antes de instalar el baseline.

```powershell
isql -x -user $env:FB_USER -password $env:FB_PASSWORD localhost:D:\Firebird\data\MIG_DEV.fdb > MIG_DEV-metadata.sql
isql -x -user $env:FB_USER -password $env:FB_PASSWORD localhost:D:\Firebird\data\MIG_PROD_A.fdb > MIG_PROD_A-metadata.sql
isql -x -user $env:FB_USER -password $env:FB_PASSWORD localhost:D:\Firebird\data\MIG_PROD_B.fdb > MIG_PROD_B-metadata.sql
fc /b MIG_DEV-metadata.sql MIG_PROD_A-metadata.sql
fc /b MIG_DEV-metadata.sql MIG_PROD_B-metadata.sql
```

Tambien puede comprobar los datos con `SELECT * FROM VW_CONTRATOS_CLIENTES;` y
`SELECT * FROM SP_CONTRATOS_CLIENTE(1);` en `isql`.

Registre la version exacta y la diferencia de IDs sin incluir credenciales:

```powershell
isql -z
@'
SELECT TRIM(RDB$RELATION_NAME) AS NOMBRE, RDB$RELATION_ID AS ID_INTERNO
  FROM RDB$RELATIONS
 WHERE RDB$RELATION_NAME IN ('CLIENTES', 'CONTRATOS', 'DET_CONTRATOS', 'PRODUCTOS')
 ORDER BY 1;
'@ | isql -user $env:FB_USER -password $env:FB_PASSWORD `
  localhost:D:\Firebird\data\MIG_DEV.fdb
```

## Reconstruccion desde cero

1. Retire solamente las tres FDB de prueba con el procedimiento operativo
   autorizado.
2. Cree `MIG_DEV` y `MIG_PROD_A` vacias; aplique el objeto temporal solo a
   `MIG_PROD_A`, e instale baseline y datos en ambas.
3. Genere un nuevo backup de `MIG_DEV` y restaurelo como `MIG_PROD_B`.
4. Exporte y compare metadatos antes de ejecutar pruebas de migraciones.

## Validacion

El 9 de diciembre de 2026 se ejecutaron los pasos anteriores en tres bases
descartables nuevas, con `isql -b -ch ISO8859_1`, `gbak -b` y `gbak -c`.
Se crearon dos bases independientes, se creó y eliminó la tabla temporal en
la segunda, se aplicaron `client-baseline.sql` y `client-data.sql` a ambas y
se restauró un backup de la primera en la tercera. La versión de isql fue
`WI-V3.0.10.33601 Firebird 3.0`; el motor informó `3.0.10` y las tres bases
informaron charset predeterminado `ISO8859_1`.

La consulta de `RDB$RELATION_ID` devolvió:

| Relación | Independiente A | Independiente B | Restaurada |
|---|---:|---:|---:|
| CLIENTES | 128 | 129 | 128 |
| PRODUCTOS | 129 | 130 | 129 |
| CONTRATOS | 130 | 131 | 130 |
| DET_CONTRATOS | 131 | 132 | 131 |

Las bases y el backup de esta ejecución quedaron en el directorio descartable
`C:\Users\Public\fb-metadatos-7ede8590580b490fbcfddf16c98eba63`. Esta
comprobación de preparación no certifica todavía hashes ni equivalencia de
todos los metadatos; esas verificaciones corresponden a las tareas posteriores.
