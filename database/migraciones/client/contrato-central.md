# Contrato local frente al repositorio central

Comparación documental contra `database/migraciones/repository/schema.sql`, sin
modificar el motor central.

| Contrato central | Representación cliente | Resultado |
|---|---|---|
| `DB_PUBLICACIONES_MIGRACIONES.ID_OPERACION` único | `DB_MIGRACIONES.ID_OPERACION` único | Compatible para reintentos locales. |
| Publicación única por `COD_SCRIPT` | `COD_SCRIPT_OFICIAL` y `NOMBRE_SCRIPT_OFICIAL` únicos | Compatible; no hay FK entre bases. |
| Auditorías de publicación identificadas por operación y auditoría de origen | `DB_MIGRACIONES_AUDITORIAS` relaciona una auditoría local con una migración y la hace única | Compatible para conservar los IDs exactos que recibirá la consolidación futura. |
| Estado `PENDIENTE`/`CONSOLIDADA` con fecha coherente | `CONSOLIDADA` y `FECHA_CONSOLIDACION_UTC` con el mismo invariante | Compatible. |

El cliente no replica `COD_PUBLICACION`, autor ni entorno central, y no intenta
ejecutar consolidación funcional. `DB_VERSIONES_OBJETOS` sigue siendo un
inventario exclusivamente local de objetos internos: no es un `COD_OBJETO` del
catálogo central ni infiere versión equivalente. No se detectó una
incompatibilidad que requiera abrir un change central.
