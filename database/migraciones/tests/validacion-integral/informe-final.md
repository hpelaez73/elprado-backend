# Informe final de validación integral SQL (M55A)

> Registro histórico. Los defectos se corrigieron después; la decisión vigente está en [informe-revalidacion.md](informe-revalidacion.md).

**Decisión: NO-GO.** Los motores SQL central y cliente no están en condiciones de habilitar la publicación y ejecución de migraciones desde .NET.

Fecha: 2026-12-27.

## Motivo

El repositorio central no permite actualizar ni eliminar el hash oficial de un objeto ya publicado (H06, crítico). Después del alta de un objeto no se puede publicar ninguna modificación ni baja, que es la función principal del sistema.

Además hay cuatro defectos altos sin resolver: H01, H02, H04 y H12. Según los criterios acordados, un solo defecto crítico o alto sin resolver ya impide el GO.

## Resultados

| Ronda | Alcance | PASS | FAIL | Pendientes o bloqueados |
|---|---|---:|---:|---:|
| 1 | Instalación, preservación e integridad (M55A-01 a 11) | 10 | 1 | 0 |
| 2 | Auditoría, exclusiones y metadatos (M55A-12 a 18) | 7 | 0 | 0 |
| 3 | Concurrencia, bloqueos y atomicidad (M55A-19 a 26) | 8 | 0 | 0 |
| 4 | Contrato central-cliente (M55A-27 a 30) | 0 | 4 | 0 |
| **Total** | | **25** | **5** | **0** |

Fallan M55A-08, 27, 28, 29 y 30. M55A-08 se había registrado como PASS y se revisó a FAIL, porque su ejecución no probó las dos variantes de H01 que reprodujo M55A-28. M55A-14 y M55A-24 pasan, pero confirmaron H02 y H10.

Lo que quedó demostrado:

- El bloqueo de despliegue es exclusivo con concurrencia real, sobrevive a la caída del proceso y es independiente entre bases.
- La recuperación exige todos sus datos y sólo deja evidencia al confirmarse.
- DDL, auditoría, historial y hashes se revierten juntos.
- La instalación cliente conserva la estructura y los datos de negocio.
- Los hashes canónicos coinciden entre tres bases equivalentes.

## Defectos abiertos

El detalle, la reproducción y la propuesta de cada uno están en [hallazgos.md](hallazgos.md).

| ID | Severidad | Defecto | Motor | Condición para el GO |
|---|---|---|---|---|
| H06 | Crítico | El hash oficial vigente no puede cambiar ni eliminarse. | Central | Corregir |
| H01 | Alto | Se agregan auditorías a una publicación consolidada y se sacan detalles de un script publicado. | Central | Corregir |
| H02 | Alto | La auditoría omite objetos con prefijos `DB_`, `SPDB_`, `EX_` y `DDL_` que el inventario considera de negocio. | Cliente | Corregir |
| H04 | Alto | El identificador de auditoría admite valores ambiguos o vacíos. | Central | Corregir |
| H12 | Alto | Toda base cliente se instala como `DEV`. | Cliente | Corregir |
| H10 | Medio o alto | No hay concesiones para operar el bloqueo con un usuario distinto del propietario. | Cliente | Definir el usuario del ejecutor; corregir si no es el propietario |
| H11 | Medio | El mismo UUID en mayúsculas y minúsculas cuenta como dos operaciones. | Ambos | Corregir o aceptar expresamente |
| H13 | Medio | `MIG_REPOSITORIO` está instalada con una versión anterior del código. | Entorno de prueba | Reinstalar y repetir M55A-29 |

H03 y H05 no se reprodujeron en las condiciones probadas. H07 y H09 se corrigieron durante la validación. H08, la corrupción de una copia de `MIG_DEV`, se mitigó recreando la base, pero su causa sigue sin diagnosticar.

## Camino al GO

1. Abrir un change para corregir H01, H02, H04, H06, H11 y H12, y resolver H10 una vez elegido el usuario del ejecutor. Este change no permite modificar los motores.
2. Reinstalar los motores corregidos en las bases de prueba. Recrear una base autorizada requiere aprobación expresa.
3. Repetir M55A-01, 02, 06, 08, 12, 14, 18, 24 y 27 a 30, y las Rondas 3 y 4 completas como regresión.
4. Emitir una nueva decisión.

El ejecutor .NET debe contemplar además que, en una carrera por el bloqueo, el perdedor recibe SQLSTATE 40001 y no la excepción propia del motor.

## Identidad de lo validado

- Commit de referencia de las Rondas 3 y 4: `3ecfdcddef56f19fe127a609270076557207d6b3`, con los motores sin cambios locales. Los harness de esas rondas están en el working tree, aún sin commit.
- Las Rondas 1 y 2 partieron de `4c2b5bcbd67bfa2221ccdbf355b1c1a8b4cc83b7` más las correcciones registradas en [resultados.md](resultados.md).
- Firebird 3.0.10, Dialect 3, usuario efectivo SYSDBA salvo en M55A-24.

| Base | Página | Charset | Uso |
|---|---:|---|---|
| `MIG_REPOSITORIO` | 8192 | ISO8859_1, con dominios de texto UTF8 (H13) | Contrato central |
| `MIG_DEV` | 4096 | ISO8859_1 | Cliente principal |
| `MIG_PROD_A`, `MIG_PROD_B` | 4096 | ISO8859_1 | Instalación, independencia e identidad |

También se usaron bases auxiliares: `MIG_REPOSITORIO_AUX`, `M55A-03-CLIENTE-AUX`, `M55A-03-RETRY-AUX` y los fixtures CM1.

SHA-256 de los scripts con los defectos abiertos:

| Script | SHA-256 |
|---|---|
| `repository/triggers.sql` | `c4eea3ae7f41c8057d031e980495154a61ff6fa53e8d3f6a4a79afa975909257` |
| `repository/schema.sql` | `e2faf104df6f9d9eee3ff8f7d9df877e600f25edc9aecfeca4a6395c783e5577` |
| `repository/domains.sql` | `04d1084aecaa678c56c65f4e8caccd5c65038229344d7de534fb4b1e47e5f17b` |
| `client/domains.sql` | `d3b908b76b0ab9af41164b6fd14be08c064371c6d2884c1f25a366b257f4cd8f` |
| `client/procedures.sql` | `bd1eeb02d16654010165ab4d0eb38dfac6410763382bc4b21458413a64dfe0b9` |
| `client/seed.sql` | `fa519e2a2c1963d7b5efa38d1552cc99debfc6849b454cd953b5bef569ded13b` |
| `client/triggers.sql` | `4b617502677859bc6cdbadca0cf4ec150d476804e49e1eb74f28e0ea8e7805e0` |

## Limitaciones

- **Auditoría de `ALTER`:** M55A-12 sólo comprobó con aserciones los `CREATE`. Los `DROP` de los ocho tipos se verificaron después en los eventos persistidos, y `ALTER` sólo está probado para tablas. Falta cubrirlo en los otros siete tipos.
- **Baseline simulada:** se marcó `INICIALIZADA` por SQL para habilitar la Ronda 3. No se validó el flujo real de inicialización.
- **Contrato simulado:** la Ronda 4 prueba capacidad de representación en transacciones revertidas; no certifica publicación, ejecución ni reconciliación.
- **Repositorio desactualizado:** la Ronda 4 usó la `MIG_REPOSITORIO` instalada. Los triggers involucrados en H01 y H06 coinciden con el código vigente, pero los dominios de texto no.
- **Usuarios:** M55A-24 validó privilegios SQL con conexiones embebidas, no el inicio de sesión contra el servidor.
- **Entorno:** una sola versión de Firebird, bases pequeñas y ejecución en una única máquina. No se midió rendimiento.

## Riesgos

- Si se habilita la publicación sin corregir H06, el primer cambio sobre un objeto ya publicado fallará.
- Desactivar el trigger para sortear H06 eliminaría la protección del hash oficial.
- Con H12, una herramienta que confíe en `ENTORNO` puede tratar una base productiva como desarrollo.
- La causa de H08 es desconocida, por lo que podría repetirse.

## Estado final y evidencia

- Los tres bloqueos están `LIBRE` y `gfix -v -full -n` no informó errores en las cuatro bases.
- En las bases cliente permanecen los eventos de historial de bloqueos, que son inmutables. En `MIG_DEV` permanecen además auditorías de DDL de la Ronda 2.
- Trazabilidad verificada: los 30 casos tienen resultado en [matriz-pruebas.md](matriz-pruebas.md) y detalle en [resultados.md](resultados.md). Ninguno quedó pendiente ni bloqueado.
- Las Rondas 3 y 4 se reproducen según [README.md](README.md). Las salidas de consola no se versionan.

El change no debe archivarse hasta recibir aprobación expresa de este resultado.
