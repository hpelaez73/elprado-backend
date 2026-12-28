# Contrato local frente al repositorio central

Comparación documental contra `database/migraciones/repository/schema.sql`, sin
modificar el motor central.

| Contrato central | Representación cliente | Resultado |
|---|---|---|
| `DB_PUBLICACIONES_MIGRACIONES.ID_OPERACION` único | `DB_MIGRACIONES.ID_OPERACION` único | Compatible para reintentos locales. Ambas bases aceptan sólo el UUID en minúsculas 8-4-4-4-12 y rechazan otras formas sin normalizarlas. |
| Publicación única por `COD_SCRIPT` | `COD_SCRIPT_OFICIAL` y `NOMBRE_SCRIPT_OFICIAL` únicos | Compatible; no hay FK entre bases. |
| Auditorías de publicación identificadas por operación y auditoría de origen | `DB_MIGRACIONES_AUDITORIAS` relaciona una auditoría local con una migración y la hace única | Compatible: `ID_AUDITORIA_ORIGEN` es el mismo `INTEGER` positivo que `COD_AUDITORIA`, sin conversión a texto. |
| Entornos sembrados `DEV`, `PROD_A` y `PROD_B` | `DB_CONFIGURACIONES.ENTORNO`, asignado una vez con `SPDB_CONFIGURAR_ENTORNO` | Compatible; sin entorno no hay baseline inicializada. |
| Estado `PENDIENTE`/`CONSOLIDADA` con fecha coherente | `CONSOLIDADA` y `FECHA_CONSOLIDACION` con el mismo invariante | Compatible. |
| Fechas en hora local de Argentina | Mismo contrato | Compatible: véase [Fechas](../README.md#fechas). |

El cliente no replica `COD_PUBLICACION`, autor ni entorno central, y no intenta
ejecutar consolidación funcional. `DB_VERSIONES_OBJETOS` sigue siendo un
inventario exclusivamente local de objetos internos: no es un `COD_OBJETO` del
catálogo central ni infiere versión equivalente.

La validación M55A detectó que las identidades de auditoría y operación no eran
equivalentes (H04 y H11); se corrigieron en ambos motores con el change
`migraciones-corregir-hallazgos-motores-sql`.
