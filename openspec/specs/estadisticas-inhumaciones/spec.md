# estadisticas-inhumaciones Specification

## Purpose

Proporcionar indicadores agregados, reproducibles y no personales de inhumaciones a partir de los períodos de permanencia registrados por fallecido.

## Requirements

### Requirement: Primera inhumación única por fallecido

El sistema SHALL clasificar la primera inhumación de cada fallecido como el mínimo de `FECHA_INHUMACION` de sus filas de `DET_INHUMADOS` agrupadas por `COD_INHUMADO`. Cada fallecido SHALL aportar como máximo una primera inhumación, aunque tenga varios períodos de permanencia.

#### Scenario: Reinhumación posterior

- **WHEN** un fallecido tiene dos o más filas de permanencia
- **THEN** sólo integra el mes de la menor `FECHA_INHUMACION`

### Requirement: Estado actual por período abierto

El sistema SHALL considerar actualmente inhumado a un fallecido cuando exista al menos una de sus filas con `FECHA_EXHUMACION IS NULL`. El fallecido SHALL aportar una sola vez al total actual, incluso si existen varias filas abiertas.

#### Scenario: Una inhumación abierta

- **WHEN** un fallecido tiene una única fila con `FECHA_EXHUMACION` nula
- **THEN** integra una vez el total de actualmente inhumados

#### Scenario: Varias permanencias cerradas y una abierta

- **WHEN** un fallecido tiene varias filas cerradas y una fila abierta
- **THEN** integra una vez el total actual y no integra una exhumación definitiva

### Requirement: Exhumación definitiva por ausencia de período abierto

El sistema SHALL clasificar una exhumación definitiva cuando un fallecido no tenga ninguna fila con `FECHA_EXHUMACION IS NULL`. Su fecha SHALL ser el máximo de `FECHA_EXHUMACION` entre sus filas y cada fallecido SHALL aportar como máximo una exhumación definitiva.

#### Scenario: Una inhumación posteriormente exhumada

- **WHEN** un fallecido tiene una única fila cerrada
- **THEN** integra una exhumación definitiva en el mes de su `FECHA_EXHUMACION`

#### Scenario: Exhumación seguida de reinhumación

- **WHEN** una fila cerrada es seguida por otra fila abierta del mismo fallecido
- **THEN** la exhumación previa no se cuenta como definitiva y el fallecido integra el total actual

#### Scenario: Varias permanencias cerradas

- **WHEN** un fallecido tiene varias filas y todas tienen `FECHA_EXHUMACION`
- **THEN** integra una sola exhumación definitiva en el mes de la mayor fecha de exhumación

### Requirement: Fechas coincidentes sin ambigüedad temporal

El sistema SHALL clasificar el estado por la existencia de filas abiertas y no por comparar fechas máximas ni por la paridad de movimientos. Una `FECHA_INHUMACION` y una `FECHA_EXHUMACION` iguales SHALL conservar la clasificación derivada del estado abierto o cerrado de las filas.

#### Scenario: Fechas de inhumación y exhumación iguales

- **WHEN** una fila cerrada tiene iguales `FECHA_INHUMACION` y `FECHA_EXHUMACION`
- **THEN** integra la exhumación definitiva si el fallecido no tiene ninguna fila abierta

### Requirement: Anomalía de múltiples períodos abiertos

El sistema SHALL detectar como anomalía de datos que un fallecido tenga más de una fila abierta. Esa anomalía SHALL conservar un único aporte al total actual, no SHALL generar exhumación definitiva y no SHALL exponer identificadores individuales en las estadísticas.

#### Scenario: Múltiples filas abiertas

- **WHEN** un fallecido tiene más de una fila con `FECHA_EXHUMACION` nula
- **THEN** se identifica la anomalía y el fallecido se cuenta una única vez como actualmente inhumado

### Requirement: Agregación sin duplicación de movimientos ni ubicaciones

Los indicadores SHALL agrupar primero por `COD_INHUMADO` y no SHALL usar `INHUMACION` ni `DET_INHUMADOS_LUGARES` como fuentes de conteo. Los cambios de parcela y los períodos intermedios no SHALL crear primeras inhumaciones ni exhumaciones definitivas adicionales.

#### Scenario: Traslado entre parcelas

- **WHEN** un fallecido tiene períodos en distintas parcelas
- **THEN** conserva un único aporte según sus fechas agregadas y su estado de filas abiertas

### Requirement: Variación neta como saldo de movimientos estadísticos

El sistema SHALL calcular `VARIACION_NETA` como primeras inhumaciones menos exhumaciones definitivas del período. El valor SHALL representar un saldo de movimientos estadísticos y no una cantidad exacta de parcelas ocupadas.

#### Scenario: Variación neta y ocupación física

- **WHEN** el resumen devuelve una variación neta para un período
- **THEN** el indicador expresa exclusivamente la diferencia entre los movimientos estadísticos clasificados
