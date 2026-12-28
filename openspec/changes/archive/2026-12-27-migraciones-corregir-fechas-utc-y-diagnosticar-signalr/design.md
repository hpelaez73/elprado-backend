# Diseño

## Contexto

El motivo está en [proposal.md](proposal.md). Referencia: commit `31fa182`. Los hechos marcados como *verificados* se comprobaron el 2026-12-27 sin tocar bases del proyecto: una base Firebird 3.0.10 embebida y descartable fuera del repositorio, y la suite API sin modificar.

Restricciones:

- Firebird 3 no tiene tipos con zona ni una expresión SQL que devuelva UTC. `CURRENT_TIMESTAMP` es la hora local del servidor.
- El trigger `DDL_AUDITAR_DB` registra DDL emitidos desde cualquier herramienta, sin .NET de por medio: la fecha debe obtenerla el motor.
- El solicitante descartó `fbudf` porque desaparecerá en versiones posteriores, y confirmó que todos sus servidores están en Argentina.
- Los instaladores son de una sola ejecución y no hay instalaciones fuera de las bases de prueba.

### Inventario de fechas

Son 21 columnas: 16 con `DEFAULT CURRENT_TIMESTAMP` y 5 que admiten nulo. Todas son `TIMESTAMP`. Las tablas muestran el nombre actual; el nuevo es el mismo sin `_UTC`. La categoría describe quién aporta el valor:

- **Registro:** momento del alta de la fila.
- **Actualización:** momento del último cambio.
- **Transición:** momento de un cambio de estado.
- **Informada:** momento de un hecho externo, que puede ser anterior al registro.

**Cliente (10)**

| Columna | Origen actual | Significado | Inmutable | Categoría |
|---|---|---|---|---|
| `DB_AUDITORIA_CAMBIOS.FECHA_AUDITORIA_UTC` | DEFAULT, por `DDL_AUDITAR_DB` | Momento del DDL | Es evidencia, sin trigger que lo impida | Registro |
| `DB_HISTORIAL_BLOQUEOS.FECHA_EVENTO_UTC` | DEFAULT, por los procedimientos de bloqueo | Adquisición, liberación o recuperación | **Sí**, por trigger | Registro |
| `DB_VERSIONES_OBJETOS.FECHA_REGISTRO_UTC` | DEFAULT, por `seed.sql` | Alta de la versión interna | No | Registro |
| `DB_OBJETOS_DESCARTADOS.FECHA_DESCARTE_UTC` | DEFAULT, escritura directa | Momento del descarte | No | Registro |
| `DB_CONFIGURACIONES.FECHA_ACTUALIZACION_UTC` | DEFAULT en `seed.sql`; `SPDB_CONFIGURAR_ENTORNO`; `M55A-19-preparar-baseline.sql` | Último cambio | No | Actualización |
| `DB_HASHES_OBJETOS.FECHA_ACTUALIZACION_UTC` | DEFAULT sólo en el alta; al modificar la informa quien cambia la fila (D8) | Último cambio | No | Actualización |
| `DB_BLOQUEO_DEPLOY.FECHA_ADQUISICION_UTC` | `SPDB_ADQUIRIR_…` y `SPDB_RECUPERAR_…` | Adquisición vigente | No | Transición |
| `DB_BLOQUEO_DEPLOY.FECHA_LIBERACION_UTC` | `SPDB_LIBERAR_…` | Última liberación | No | Transición |
| `DB_MIGRACIONES.FECHA_CONSOLIDACION_UTC` | La informa quien consolida | Paso a consolidada | No | Transición |
| `DB_MIGRACIONES.FECHA_APLICACION_UTC` | DEFAULT | Aplicación del script | No | Informada |

**Repositorio central (11)**

| Columna | Origen actual | Significado | Inmutable | Categoría |
|---|---|---|---|---|
| `DB_ENTORNOS.FECHA_ALTA_UTC` | DEFAULT, por `seed.sql` | Alta del entorno | No | Registro |
| `DB_SCRIPTS_MIGRACIONES.FECHA_CREACION_UTC` | DEFAULT | Creación del script | **Sí**, una vez publicado | Registro |
| `DB_PUBLICACIONES_MIGRACIONES.FECHA_CONFIRMACION_UTC` | DEFAULT | Inserción de la publicación (no el instante del COMMIT) | **Sí** | Registro |
| `DB_RESOLUCIONES_CONFLICTO.FECHA_RESOLUCION_UTC` | DEFAULT | Momento de la resolución | No | Registro |
| `DB_CAMBIOS_OBJETOS_CLIENTES.FECHA_REGISTRO_UTC` | DEFAULT | Alta del cambio | No | Registro |
| `DB_REGLAS_EXCLUSION.FECHA_ALTA_UTC` | DEFAULT | Alta de la regla | No | Registro |
| `DB_HASHES_OBJETOS.FECHA_ACTUALIZACION_UTC` | DEFAULT sólo en el alta; al modificar la informa quien cambia la fila (D8) | Último cambio | No | Actualización |
| `DB_ENTORNOS.FECHA_BAJA_UTC` | La informa quien da la baja | Baja lógica | No | Transición |
| `DB_PUBLICACIONES_MIGRACIONES.FECHA_CONSOLIDACION_UTC` | La informa quien consolida | Paso a consolidada | **Sí**, una vez consolidada | Transición |
| `DB_ENTORNOS_MIGRACIONES.FECHA_APLICACION_UTC` | DEFAULT | Aplicación en el entorno | No | Informada |
| `DB_ENTORNOS_CAMBIOS_PEND.FECHA_DETECCION_UTC` | DEFAULT | Detección del cambio | No | Informada |

**Consumidores actuales.** En SQL: `SPDB_ESTADO_BLOQUEO_DEPLOY` devuelve la adquisición, el índice `IX_DB_PEND_ENTORNO_FECHA` ordena pendientes, y dos `CHECK` y el trigger `BIU_DB_PUBLICACIONES` exigen o comparan fechas. En pruebas: `integridad.sql` y `M55A-Ronda4` escriben la consolidación con `CURRENT_TIMESTAMP`, y `M55A-Ronda3` compara el estado del bloqueo como texto. **No hay código .NET productivo que lea ni escriba estas columnas**: API y Agent sólo ejecutan sondas `SELECT 1`. Sus fechas propias (JWT, presencia, Ping) usan `DateTimeOffset.UtcNow` y son correctas.

`CONTRATOS.FECHA_ALTA`, de las fixtures, es una fecha de negocio sin sufijo y queda fuera.

## Objetivos y límites

**Objetivos:** que el nombre y la documentación de cada fecha coincidan con lo que guarda, que .NET las convierta de una única manera, y que la causa de la falla SignalR quede demostrada antes de corregirla.

**No objetivos:** guardar UTC en los motores SQL, admitir servidores en otra zona, cambiar quién asigna cada fecha y crear un script de actualización de bases instaladas.

## Decisiones

### D1. Hora local de Argentina y nombres sin `_UTC`

Las fechas de ambos motores representan la hora local de Argentina. Se conserva `CURRENT_TIMESTAMP`, que da ese valor sólo si el servidor tiene bien configurados la zona **y** el reloj, y se quita el sufijo de las 21 columnas. El nombre sin sufijo sigue el uso del resto de la base (`CONTRATOS.FECHA_ALTA`), y ninguna tabla queda con nombres repetidos.

| Alternativa | Por qué no |
|---|---|
| `getExactTimestampUTC` de `fbudf` | Descartada por el solicitante: las funciones externas clásicas desaparecerán. |
| UTC calculado con una diferencia medida por servidor | El solicitante eligió hora local: todos los servidores comparten zona y no se necesita mantener una medición. |
| Función externa propia (UDR) | Obliga a desplegar un binario en cada servidor. |
| Conservar `_UTC` y sólo documentar | El nombre seguiría induciendo a error. |

**Verificación de cada servidor Firebird.** Son dos controles independientes, porque uno puede estar bien y el otro mal:

| Control | Cómo se verifica | Criterio |
|---|---|---|
| Zona horaria | Configuración del sistema operativo (`tzutil /g` en Windows o su equivalente) | Es la de Argentina (`Argentina Standard Time` o `America/Argentina/Buenos_Aires`). No basta con que hoy coincida la hora: Brasilia también usa UTC−3 y tiene otras reglas. |
| Reloj | Sincronización activa con una fuente confiable, y `CURRENT_TIMESTAMP` obtenido por el servicio Firebird frente a una referencia UTC externa convertida a Argentina | Diferencia de hasta 5 s, descontando la demora de la consulta |

Se verifica antes de instalar con datos reales y después de cambiar el servidor, su zona o su fuente de hora. Si se corrige la zona, se reinicia el servicio Firebird antes de repetir el control. Se registran servidor, zona, fuente, diferencia y fecha. El límite de 5 s es un valor propuesto para trazabilidad; no interviene en el orden de los eventos.

### D2. Alcance del renombre

- Columnas en `schema.sql`, `procedures.sql` y `triggers.sql`, con sus `CHECK` y el índice `IX_DB_PEND_ENTORNO_FECHA`, que conserva su nombre.
- Dominios: `DM_FECHA_UTC` pasa a `DM_FECHA` y `DM_MIG_FECHA_UTC` a `DM_MIG_FECHA`. El segundo figura en `SPDB_ES_OBJETO_INTERNO`: si no se actualiza allí, el motor lo trataría como un objeto del negocio.
- `SPDB_ESTADO_BLOQUEO_DEPLOY` devuelve `FECHA_ADQUISICION`.
- Pruebas y documentación que usan los nombres actuales. El change archivado del repositorio no se edita.

No cambian los `DEFAULT`, los triggers ni las reglas de integridad. La fecha de los hashes se trata en D8.

### D3. Contrato para .NET

*Verificado* con `FirebirdSql.Data.FirebirdClient` 10.3.4: `DateTimeOffset` como parámetro produce `ArgumentException`; `DateTime.Kind` se ignora y el valor se guarda tal cual; al leer, `Kind` es siempre `Unspecified` y el valor se trunca a 100 µs.

**Escritura.** .NET sigue trabajando en UTC. Parte de un `DateTimeOffset` o de un `DateTime` con `Kind = Utc`, lo convierte con `TimeZoneInfo` y la zona explícita `America/Argentina/Buenos_Aires`, y envía el `DateTime` resultante. Rechaza `Local` y `Unspecified`. No usa `DateTime.Now` ni la zona del equipo. Cuando la fecha es la del registro, conviene omitirla y dejar que la asigne el motor.

**Lectura.** Un `TIMESTAMP` local no guarda desplazamiento, así que no siempre identifica un instante único:

| Hora local leída | Ejemplo real | Comportamiento |
|---|---|---|
| Única | 2026-12-27 15:40 | Se convierte a UTC. La ida y vuelta es exacta hasta 100 µs. |
| Ambigua (ocurrió dos veces) | 2009-03-14 23:30 | Se devuelve la hora local, marcada como ambigua, con sus dos instantes posibles. No se elige uno. |
| Inexistente (salteada) | 2008-10-19 00:30 | Se devuelve la hora local, marcada como inexistente, sin instante UTC. No se corrige. |

*Verificado* en .NET 7 con ambos identificadores de la zona: `TimeZoneInfo.ConvertTimeToUtc` lanza `ArgumentException` para la hora inexistente, pero **para la ambigua elige UTC−3 sin avisar**: 01:30 UTC del 2009-03-15 volvería como 02:30 UTC. Por eso hay que consultar `IsInvalidTime` e `IsAmbiguousTime` antes de convertir.

- Escribir un instante que cae en una hora repetida no se rechaza, porque se perdería el registro de un hecho real. Se acepta que no se pueda recuperar el instante exacto.
- Un registro ambiguo o inexistente no debe impedir leer los demás.
- Entre 2007 y 2027, las reglas instaladas sólo muestran cambios de hora en 2007, 2008 y 2009. Las fechas actuales son únicas mientras Argentina no vuelva a cambiar la hora; en ese caso habrá que actualizar los datos de zona de los servidores Firebird y de los equipos .NET.

Todavía no hay código que use estas columnas: la regla se documenta y se prueba en el harness, sin agregar una abstracción sin consumidores. **La base no puede detectar un UTC guardado por error.**

### D4. Datos existentes

- No se convierten ni corrigen. Los valores generados por el motor ya son hora local del servidor; de los informados por terceros no hay constancia.
- Los nombres distinguen las versiones: una base con columnas `_UTC` tiene el motor anterior, y sus fechas generadas por el motor deben leerse como hora local pese al nombre.
- Este change valida sólo en bases auxiliares. Recrear `MIG_*` requiere autorización aparte y conservar las actuales como `*.pre-recreate-<fecha>.FDB`.

### D5. Prueba de fechas

Un harness .NET, `validacion-integral/M55A-Fechas`, sobre bases auxiliares `AUX_*` nuevas; rechaza cualquier otro nombre.

- Falla si el catálogo conserva columnas, parámetros o dominios con `_UTC`. Por eso debe fallar contra el motor de `31fa182`.
- Compara cada fecha generada con `DateTime.UtcNow` convertido a la zona de Argentina, antes y después de la operación.
- Prueba la ida y vuelta de las tres fechas informadas con horas únicas, y el comportamiento de D3 con las horas ambigua e inexistente de la tabla.
- Comprueba la semántica de `FECHA_ACTUALIZACION` de los hashes (D8).
- Antes de empezar controla la zona del equipo y la hora del servidor. Si alguna no es correcta, informa **BLOQUEADA** por configuración del equipo. Como corre en la misma máquina que Firebird, no reemplaza la verificación del reloj contra una referencia externa.

### D6. Diagnóstico SignalR

**Evidencia reunida** con el código sin modificar, en grupos de hasta 14 procesos `dotnet test` simultáneos:

| Ejecución | Corridas | Fallas | Punto de falla |
|---|---:|---:|---|
| Prueba aislada | 21 | 7 | Línea 132, `TaskCanceledException` |
| Suite API completa | 2 | 1 (67/68) | Línea 132, `TaskCanceledException` |
| Suite Agent | 1 | 0 (19/19) | — |

La línea 132 es la espera de 30 s hasta que el Agent vuelve a registrarse. Es la misma que consta en el [registro del 2026-12-04](../2026-12-04-migraciones-acceso-datos-firebird/tasks.md). Las corridas exitosas duraron entre 33 y 38 s; las fallidas, entre 31 y 33 s.

**Límite de esta evidencia:** hubo hasta 14 procesos simultáneos y no se midió la carga. Alcanza para ubicar la falla, pero no para descartar que la saturación influya. Las mediciones de confirmación se harán sin paralelismo.

**Mecanismo propuesto:**

1. `Context.Abort()` cierra al cliente sin pasar por la reconexión automática (*verificado* en un cliente mínimo, 10 de 10). Por eso `AgentRetryPolicy` no interviene y reintenta `RunAsync`.
2. `RunAsync` no reinicia `attempt` al conectarse. El fallo inicial que provoca la prueba ya consumió un paso.
3. Con tres fallos de token, las esperas son 2 + 4 + 8 + 16 = 30 s, cada una con ±20 %: entre 24 y 36 s. El plazo de la prueba es exactamente 30 s. Una simulación da 50 % de excesos.

**Estado:** el punto de falla está identificado y el mecanismo explica las duraciones, pero falta medir los intentos dentro de la prueba. Hasta entonces es la hipótesis principal, no una conclusión.

| Hipótesis | Observación que la confirma o descarta |
|---|---|
| Espera acumulada mayor que 30 s | Cuatro intentos separados por ~2, 4, 8 y 16 s, y el plazo vence antes del cuarto |
| Aborto de una conexión equivocada | `ConnectionProbe.Context` no corresponde al Agent vigente |
| Cierre perdido en el Agent | No hay ningún intento de token después del aborto |
| Reconexión completada pero no registrada | El cuarto intento ocurre a tiempo y el registro no cambia |
| Otras esperas (5 s, 2,5 s, revocación) | Falla en otra línea; no ocurrió en 23 corridas |

**Medición.** Se registran con reloj monotónico el momento del aborto, cada solicitud de token, el intervalo entre intentos, la reconexión y el vencimiento del plazo. Los intervalos se obtienen en la prueba, sin modificar el Agent. Se ejecuta un solo proceso `dotnet test` por vez, con la solución ya compilada y sin otras suites, bases de prueba ni compilaciones en curso; se anota la carga de CPU al iniciar cada corrida.

**Criterio de confirmación**, con las corridas en serie:

1. Los intervalos medidos siguen la secuencia 2, 4, 8 y 16 s, con ±20 %, en las corridas exitosas y en las fallidas.
2. Hay al menos una falla en la línea 132, y en todas ellas el plazo de 30 s vence antes del cuarto intento.
3. Ninguna de esas fallas se explica por otra hipótesis de la tabla.

Si no se cumplen los tres puntos, la causa no queda confirmada y no se modifica el Agent.

El informe previo menciona otra corrida con una sola prueba fallida que no se identificó. No puede atribuirse a esta causa.

### D7. Corrección SignalR

**Aprobada por el solicitante el 2026-12-27, condicionada a confirmar la causa.** Si las mediciones confirman la hipótesis, `RunAsync` reiniciará `attempt` después de una conexión establecida. Las esperas del escenario pasan a 1 + 2 + 4 + 8 = 15 s, entre 12 y 18 s, y el plazo de 30 s queda sin cambios. También corrige un efecto real: hoy un Agent que tuvo fallos en el pasado tarda más en recuperarse de un corte nuevo, hasta 60 s.

Alternativa: cambiar sólo la prueba, con un plazo de 45 s calculado a partir de la política. Sería estable, pero conservaría la acumulación en el Agent, y el pedido excluye resolverlo sólo con más tiempo.

Las esperas se comprobarán también con una prueba determinista, inyectando la función de espera mediante una ampliación del constructor interno, que hoy sólo admite configurar el transporte.

Si no se confirma, no se corrige: se registran corridas y tiempos, y la tarea queda pendiente.

### D8. Fecha de actualización de los hashes

El motor sólo completa `FECHA_ACTUALIZACION` en el alta, mediante el `DEFAULT`. No hay trigger que la renueve, y este change no lo agrega. La responsabilidad queda así:

| Tabla | Quién la informa al modificar | Cuándo |
|---|---|---|
| `DB_HASHES_OBJETOS` del cliente | El componente que inicializa la baseline, consolida una migración o refresca el estado actual | Al cambiar cualquier hash, `EXISTE_ACTUAL` o `VERSION_CANONICALIZACION` |
| `DB_HASHES_OBJETOS` del central | El servicio que publica | Al cambiar `HASH_OFICIAL` y `COD_SCRIPT` por una `MODIFICACION` |

- Esos componentes son futuros y quedan fuera de este change; aquí se fija su obligación.
- Se informa en la **misma sentencia**, con `CURRENT_TIMESTAMP`, para usar el reloj del servidor y evitar la conversión desde .NET. En el central es imprescindible: `BIUD_DB_HASHES_OBJETOS` rechaza un `UPDATE` posterior que sólo cambie la fecha, porque el hash vigente ya no coincide con el anterior de la publicación.
- Si se omite, el motor acepta el cambio y conserva la fecha vieja. No se debe usar esta fecha para decidir si un hash está vigente.
- Un DDL directo no cambia los hashes ni su fecha; su momento consta en la auditoría.

Alternativa: un trigger que la renueve. Sería más seguro, pero agrega comportamiento al motor, y el pedido es describir el actual. Puede evaluarse al implementar esos componentes.

## Riesgos y compensaciones

- [Un servidor con otra zona o el reloj mal configurado guarda una hora equivocada sin error] → se verifican por separado en cada servidor antes de instalar con datos reales y después de cada cambio (D1).
- [Un componente futuro olvida informar la fecha de un hash modificado] → queda la fecha anterior sin error; la obligación consta en las specs y en el README (D8).
- [Si Argentina vuelve a usar horario de verano, una hora se repetiría y otra no existiría cada año] → .NET informa esas horas como ambiguas o inexistentes (D3), y el orden de los eventos lo dan las claves de identidad.
- [Si un servidor se muda a otra zona, sus fechas dejan de ser comparables] → fuera del contrato; exigiría un change nuevo.
- [Un nombre sin renombrar rompe la instalación o el inventario interno] → el harness revisa el catálogo y se ejecutan las suites completas.
- [Un Agent cuya conexión se acepta y se corta repetidamente reintentará cada ~1 s] → la espera base y la variación se conservan, y los rechazos y reemplazos siguen siendo terminales.
- [El renombre toca procedimientos de bloqueo y el trigger de publicaciones] → se repiten los 30 casos M55A y los 90 de concurrencia.
- [H08 sigue abierto] → este change no lo diagnostica ni reduce el riesgo.

## Plan de adopción

1. Implementar y validar en bases `AUX_*` y en un juego auxiliar con nombres `MIG_*` ubicado fuera de `database/`.
2. Registrar resultados y SHA-256 nuevos en un informe propio. El GO del 2026-12-27 y sus hashes no se editan.
3. Solicitar por separado la recreación de las bases `MIG_*`.
4. Antes de datos reales: verificar en cada servidor Firebird la zona horaria y el reloj según D1, registrar el resultado y obtener una decisión expresa sobre el código corregido, con H08 considerado.

Reversión: volver al código anterior y descartar las bases auxiliares. No hay datos convertidos que restaurar.
