# Tareas

## 1. Validación de datos y consultas de contraste

- [x] 1.1 Confirmar en una base de prueba que cada fila de `DET_INHUMADOS` representa un período de permanencia, que la exhumación cierra la misma fila y que una reinhumación crea otra; conservar la evidencia de validación.
- [x] 1.2 Construir consultas manuales agrupadas exclusivamente por `COD_INHUMADO` para primera inhumación, períodos abiertos, exhumación definitiva y fecha máxima de exhumación; verificar una abierta, una cerrada, reinhumación y varias permanencias cerradas.
- [x] 1.3 Incorporar a las consultas de contraste fechas de inhumación/exhumación iguales y múltiples filas abiertas; verificar que las primeras se clasifican normalmente y que las segundas se detectan como anomalía sin duplicar al fallecido.

## 2. Estadísticas Firebird

- [x] 2.1 Crear una migración versionada con `ESTADISTICAS_INHUMACIONES_EVOL(P_DESDE, P_HASTA)` que genere todos los meses del rango y devuelva `ANIO`, `MES`, `INHUMACIONES` y `EXHUMACIONES`; verificar meses cero, cronología y que sólo consulte `DET_INHUMADOS`.
- [x] 2.2 Crear `ESTADISTICAS_INHUMACIONES_RES(P_DESDE, P_HASTA)` con primeras inhumaciones, exhumaciones definitivas, `VARIACION_NETA` e `INHUMADOS_ACTUALES`; verificar que el estado depende de filas abiertas, que períodos intermedios no duplican y que reinhumar revierte una exhumación definitiva.
- [x] 2.3 Medir los tiempos y planes de ambos procedimientos con datos representativos; agregar el índice mínimo sólo si las mediciones demuestran que es necesario y que no es redundante.
- [x] 2.4 Ejecutar pruebas SQL de límites mensuales, años distintos, una abierta, una cerrada, reinhumación, varias cerradas, varias cerradas y una abierta, fechas iguales y múltiples abiertas; conservar los resultados de contraste y verificar un único aporte por fallecido.

## 3. Contrato y capas de backend

- [x] 3.1 Crear DTOs públicos de resumen, evolución y observación mensual, además de filas internas de procedimientos, en `ElPrado.Dto`; verificar serialización JSON de `desde`, `hasta`, período, cuatro KPI y colecciones vacías sin campos individuales.
- [x] 3.2 Implementar `IEstadisticasInhumacionesRepository` y su repositorio Dapper parametrizado, y registrarlos mediante `IUnitOfWork` y `UnitOfWork`; verificar invocación de ambos procedimientos, resultados vacíos y meses cero.
- [x] 3.3 Implementar el servicio de estadísticas de inhumaciones con validación `YYYY-MM` y orden de rango, reutilizando las validaciones existentes; verificar formato y rango invertido sin consultar Firebird.
- [x] 3.4 Agregar un controlador dedicado bajo `api/estadisticas/inhumaciones` con `GET resumen` y `GET evolucion`, preservando `ApiResponse<T>` y autenticación de `ControladorBase`; verificar HTTP 200, 400 y 401 según corresponda.
- [x] 3.5 Añadir pruebas unitarias e integración de servicio/controlador para los contratos, los cuatro KPI, el saldo no físico de `VARIACION_NETA`, el estado a fecha de consulta y la ausencia de claves o datos personales; verificar la ejecución exitosa del proyecto de pruebas relevante.

## 5. Integración y aceptación

- [x] 5.1 Contrastar resumen y evolución con las consultas manuales de la sección 1 en una base de prueba; verificar todos los escenarios de períodos, la semántica de los cuatro KPI y la ausencia de duplicación por detalles, ubicaciones o filas abiertas múltiples.
- [x] 5.2 Ejecutar las pruebas backend pertinentes y revisar el plan Firebird final; verificar que las estadísticas de parcelas y los flujos operativos de inhumación/exhumación no cambian.

## Seguimiento del flujo

- Archivar el change después de la implementación, las validaciones de despliegue y la revisión del equipo.
