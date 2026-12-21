# Diseño

## Contexto

Ver `proposal.md` y las especificaciones del cambio. `DET_INHUMADOS` modela un período de permanencia: cada fila tiene un fallecido, una parcela, una `FECHA_INHUMACION` obligatoria y una `FECHA_EXHUMACION` opcional. La exhumación cierra la misma fila; una reinhumación crea otra. Las estadísticas de parcelas existentes aportan el patrón de Dapper, DTOs, `IUnitOfWork`/`UnitOfWork`, controlador, validación.

## Objetivos y no objetivos

**Objetivos:**

- Calcular indicadores desde un conjunto canónico de una fila agregada por `COD_INHUMADO`.
- Clasificar el estado por períodos abiertos, sin inferir orden cronológico por identificadores ni comparar máximos de inhumación y exhumación.
- Publicar resumen y evolución autenticados, agregados y sin detalle individual.
- Detectar las múltiples filas abiertas de un fallecido como anomalía sin duplicar los indicadores.

**No objetivos:**

- Modificar tablas operativas, flujos de inhumación/exhumación, estadísticas de parcelas, menú o permisos sin validación previa.
- Corregir automáticamente anomalías de períodos abiertos ni exponerlas por la API de estadísticas.
- Implementar snapshots, procesos en segundo plano, detalle individual, exportaciones o métricas de duración.

## Decisiones

### Fuente y conjunto canónico por fallecido

Los procedimientos consultarán exclusivamente `DET_INHUMADOS`, sin unir `DET_INHUMADOS_LUGARES` ni `INHUMACION`. Una consulta derivada agrupará por `COD_INHUMADO` y calculará:

- `primera_inhumacion = MIN(FECHA_INHUMACION)`;
- `ultima_exhumacion = MAX(FECHA_EXHUMACION)`;
- `periodos_abiertos = SUM(CASE WHEN FECHA_EXHUMACION IS NULL THEN 1 ELSE 0 END)`.

Desde ese conjunto, cada fallecido aporta una sola primera inhumación en el mes de `primera_inhumacion`. Si `periodos_abiertos` es mayor que cero, aporta una sola vez a `INHUMADOS_ACTUALES`; si es cero, aporta una sola exhumación definitiva en el mes de `ultima_exhumacion`. Los períodos intermedios cerrados no agregan movimientos. Una cantidad mayor que uno se tratará como anomalía de calidad de datos en consultas de control y pruebas, pero no duplicará el aporte ni se publicará con claves individuales.

Esta regla se prefiere a comparar `MAX(FECHA_INHUMACION)` con `MAX(FECHA_EXHUMACION)`: cada fila representa el ciclo completo de permanencia y la existencia de una fila abierta describe directamente el estado vigente. Las fechas iguales son válidas por motivos administrativos y no requieren desempate ni infraestructura auxiliar.

### Procedimientos y rango inclusivo de meses

La migración versionada creará:

- `ESTADISTICAS_INHUMACIONES_EVOL(P_DESDE, P_HASTA)`, con una fila por mes del rango y columnas `ANIO`, `MES`, `INHUMACIONES` y `EXHUMACIONES`.
- `ESTADISTICAS_INHUMACIONES_RES(P_DESDE, P_HASTA)`, con `INHUMACIONES`, `EXHUMACIONES`, `VARIACION_NETA` e `INHUMADOS_ACTUALES`.

El rango incluirá meses completos, desde el primer instante de `P_DESDE` hasta antes del primer instante del mes posterior a `P_HASTA`. La evolución generará un calendario mensual explícito para devolver ceros en meses sin movimientos. El resumen limitará primeras inhumaciones y exhumaciones definitivas al rango, calculará `VARIACION_NETA` como su diferencia y calculará el total actual sobre todo el historial disponible, no como cierre del período.

### Validación de datos, rendimiento y pruebas SQL

Antes y después de la migración se usarán consultas manuales agrupadas por `COD_INHUMADO` para contrastar primera inhumación, estado abierto, exhumación definitiva y filas abiertas múltiples. Los casos con fechas iguales se probarán como períodos cerrados normales. Se medirán tiempos y planes con datos representativos; se agregará un índice sólo si la evidencia lo justifica y no duplica uno existente.

### Capas backend y contratos

Se incorporarán DTOs separados del módulo de parcelas para resumen, evolución, observación mensual y filas internas de procedimientos. Un repositorio Dapper dedicado invocará ambos procedimientos parametrizados y se registrará en `IUnitOfWork` y `UnitOfWork`. El servicio validará `YYYY-MM`, el orden y el máximo de meses antes de consultar. Un controlador dedicado bajo `api/estadisticas/inhumaciones`, derivado del patrón `ControladorBase`, publicará `GET resumen` y `GET evolucion` con `ApiResponse<T>` y autenticación. Los contratos sólo expondrán filtros, períodos e indicadores agregados.

## Riesgos y compensaciones

- [Múltiples períodos abiertos] → Detectarlos en controles y pruebas, contarlos una vez como estado actual y derivar su corrección al flujo operativo.
- [Consulta histórica para estado actual] → Medir planes y tiempos; crear un índice sólo si resulta necesario y revisar su impacto de escritura.
- [Exhumación reclasificable tras una reinhumación] → Documentar que los informes reflejan el historial disponible, no un cierre contable inmutable.
- [Contratos inconsistentes] → Fijar DTOs, respuestas de ejemplo y pruebas de integración antes de construir componentes.

## Plan de migración

1. Validar las consultas canónicas y los casos de períodos abiertos/cerrados en una base de prueba.
2. Añadir la migración Firebird con los dos procedimientos de lectura.
3. Contrastar resultados, meses sin movimientos y anomalías; medir tiempos y planes y añadir un índice sólo si hace falta.
4. Desplegar el backend; el cambio es aditivo.
5. Ante un rollback, retirar las rutas; los procedimientos de lectura pueden permanecer inactivos o eliminarse mediante una migración inversa controlada.
