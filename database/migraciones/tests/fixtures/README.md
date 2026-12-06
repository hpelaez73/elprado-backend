# Fixtures de bases cliente

Estos scripts crean una baseline de negocio minima y ficticia para las tres
bases cliente de prueba: `MIG_DEV`, `MIG_PROD_A` y `MIG_PROD_B`. No contienen
objetos `DB_*`, procedimientos `SPDB_*`, datos del ERP ni el motor cliente de
migraciones.

Los scripts se escribieron para Firebird 3.0, SQL Dialect 3 y charset
predeterminado `ISO8859_1`. Ejecute cada comando desde un entorno de prueba
descartable. Las variables `FB_USER` y `FB_PASSWORD` deben estar definidas por
el operador; no se almacenan credenciales en este repositorio.

## Crear e instalar la primera base

En PowerShell, cree una base semilla vacia con el charset y dialecto
requeridos. Firebird toma las credenciales de las variables de entorno
`ISC_USER` e `ISC_PASSWORD`; asi el DDL no contiene credenciales:

```powershell
$env:ISC_USER = $env:FB_USER
$env:ISC_PASSWORD = $env:FB_PASSWORD
isql
SQL> CREATE DATABASE 'localhost:D:\Firebird\data\MIG_SEMILLA.fdb'
CON> PAGE_SIZE 8192 DEFAULT CHARACTER SET ISO8859_1;
SQL> QUIT;
```

Con la base creada, instale baseline y datos desde este directorio:

```powershell
isql -user $env:FB_USER -password $env:FB_PASSWORD `
  localhost:D:\Firebird\data\MIG_SEMILLA.fdb -i client-baseline.sql
isql -user $env:FB_USER -password $env:FB_PASSWORD `
  localhost:D:\Firebird\data\MIG_SEMILLA.fdb -i client-data.sql
```

La baseline contiene dominios, secuencias, tablas relacionadas, restricciones,
indices, una excepcion, trigger, vista y dos procedimientos. `client-data.sql`
inserta un conjunto reducido coherente y recalcula el total del contrato.

## Backup y restauracion de las tres instalaciones

Genere un backup de la base ya instalada y restaurelo en las tres ubicaciones
de prueba. Ajuste las rutas locales sin versionar los archivos resultantes.

```powershell
gbak -b -user $env:FB_USER -password $env:FB_PASSWORD `
  localhost:D:\Firebird\data\MIG_SEMILLA.fdb D:\Firebird\backups\mig-client-baseline.fbk

gbak -c -user $env:FB_USER -password $env:FB_PASSWORD `
  D:\Firebird\backups\mig-client-baseline.fbk localhost:D:\Firebird\data\MIG_DEV.fdb
gbak -c -user $env:FB_USER -password $env:FB_PASSWORD `
  D:\Firebird\backups\mig-client-baseline.fbk localhost:D:\Firebird\data\MIG_PROD_A.fdb
gbak -c -user $env:FB_USER -password $env:FB_PASSWORD `
  D:\Firebird\backups\mig-client-baseline.fbk localhost:D:\Firebird\data\MIG_PROD_B.fdb
```

La semilla usa una ruta diferente de los tres destinos, por lo que las
restauraciones no sobrescriben su origen. No ejecute estos comandos contra
produccion.

## Verificar igualdad estructural

Exporte los metadatos de cada base y compare los archivos. Al provenir del
mismo backup, deben ser identicos salvo que una herramienta agregue informacion
de conexion fuera del DDL.

```powershell
isql -x -user $env:FB_USER -password $env:FB_PASSWORD localhost:D:\Firebird\data\MIG_DEV.fdb > MIG_DEV-metadata.sql
isql -x -user $env:FB_USER -password $env:FB_PASSWORD localhost:D:\Firebird\data\MIG_PROD_A.fdb > MIG_PROD_A-metadata.sql
isql -x -user $env:FB_USER -password $env:FB_PASSWORD localhost:D:\Firebird\data\MIG_PROD_B.fdb > MIG_PROD_B-metadata.sql
fc /b MIG_DEV-metadata.sql MIG_PROD_A-metadata.sql
fc /b MIG_DEV-metadata.sql MIG_PROD_B-metadata.sql
```

Tambien puede comprobar los datos con `SELECT * FROM VW_CONTRATOS_CLIENTES;` y
`SELECT * FROM SP_CONTRATOS_CLIENTE(1);` en `isql`.

## Reconstruccion desde cero

1. Retire solamente las tres FDB de prueba con el procedimiento operativo
   autorizado.
2. Cree `MIG_SEMILLA` vacia, instale `client-baseline.sql` y cargue
   `client-data.sql`.
3. Genere un nuevo backup con `gbak -b`.
4. Restaure ese backup como `MIG_DEV`, `MIG_PROD_A` y `MIG_PROD_B`.
5. Exporte y compare metadatos antes de ejecutar pruebas de migraciones.

## Validacion

Hay una instalacion local de Firebird 3.0 disponible, pero no habia
credenciales configuradas para crear una base descartable. Para no usar ni
adivinar credenciales, los scripts no fueron ejecutados en una base real. La
validacion pendiente debe hacerse con Firebird 3.0 antes de usarlos en pruebas
integradas.
