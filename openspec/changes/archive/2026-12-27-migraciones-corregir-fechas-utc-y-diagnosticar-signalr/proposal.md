# Propuesta

## Motivo

Las 21 columnas `_UTC` de los motores SQL guardan la hora local del servidor cuando la genera el motor, porque usan `CURRENT_TIMESTAMP`. En `MIG_PROD_A` un evento de las 18:40 UTC quedó registrado como 15:40: el dato es correcto como hora argentina, pero el nombre dice otra cosa. Conviene corregirlo ahora: todavía no hay instalaciones reales ni código .NET que lea o escriba estas fechas.

Además, la prueba SignalR `Real_https_hub_supports_authenticated_presence_ping_and_disconnect` falla de forma intermitente y resta valor a la suite API como control de regresión.

## Cambios

**Fechas, en ambos motores**

- Las fechas de los motores SQL pasan a definirse como hora local de Argentina. El solicitante confirmó que todos sus servidores están en Argentina.
- **BREAKING**: las 21 columnas pierden el sufijo `_UTC` (por ejemplo, `FECHA_ALTA_UTC` pasa a `FECHA_ALTA`), igual que los dominios `DM_FECHA_UTC` y `DM_MIG_FECHA_UTC` y el parámetro de salida de `SPDB_ESTADO_BLOQUEO_DEPLOY`.
- Las reglas de asignación, los valores predeterminados y la inmutabilidad no cambian. No se agregan funciones externas ni triggers.
- Cada servidor Firebird debe tener configurada y verificada tanto la zona horaria de Argentina como la sincronización del reloj.
- Se define cómo convierte .NET entre estas fechas y UTC. La ida y vuelta se garantiza sólo cuando la hora local corresponde a un único instante; las horas ambiguas o inexistentes se informan como tales.
- Se aclara que `FECHA_ACTUALIZACION` de los hashes la informa quien modifica la fila: el motor sólo la completa en el alta.
- Los registros existentes no se modifican.

**Prueba SignalR**

- La falla se reprodujo durante el análisis, siempre en la espera de reconexión de 30 s. La espera acumulada que define el Agent en ese escenario va de 24 a 36 s.
- Primero se mide cada intento. Si se confirma esa causa, el Agent reiniciará su espera progresiva después de una conexión establecida.
- Se conservan todas las verificaciones de la prueba y se repite aislada y dentro de la suite.

**Fuera de alcance:** baseline, publicación, ejecutor, reconciliación, diagnóstico de H08 (sigue abierto), actualización de bases ya instaladas, conversión de fechas históricas y migración a Firebird 4 o posterior.

## Capacidades

### Nuevas capacidades

Ninguna.

### Capacidades modificadas

- `migraciones-motor-sql-cliente`: agrega el contrato de fechas en hora local de Argentina, su intercambio con .NET y la responsabilidad sobre la fecha de los hashes.
- `migraciones-motor-sql-repositorio`: agrega el mismo contrato y corrige la mención a "fecha UTC" en la publicación durable.
- `migraciones-comunicacion-agentes`: agrega el reinicio de la espera de reconexión tras una conexión establecida.

## Impacto

- **SQL:** `database/migraciones/client/` y `database/migraciones/repository/`. Cambian nombres de columnas y dominios, incluido el dominio que figura en el inventario interno del cliente.
- **.NET:** `AgentHubConnectionService` del Agent y pruebas. API y Contracts no cambian; sus fechas ya usan `DateTimeOffset.UtcNow`.
- **Servidores:** zona horaria de Argentina y reloj sincronizado, verificados por separado. No se instala ningún componente.
- **Validación:** cambia el código cubierto por el GO del 2026-12-27. Esa decisión se conserva como registro histórico, pero el código corregido necesita su propia revalidación antes de usarse con datos reales.
- **Riesgo principal:** un servidor con otra zona o con el reloj desviado guardaría una hora equivocada sin dar error. Se controla antes de instalar con datos reales y después de cambiar el servidor.
