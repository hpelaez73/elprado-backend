# Tareas

## 1. Contrato de tipos y modelo relacional

- [x] 1.1 Documentar en `database/migraciones/README.md` Dialect 3, UTF8/ASCII, `INTEGER` identity, UUID de operación, límites de textos, SHA-256 hexadecimal y timestamps UTC a 100 microsegundos; verificar que cada tipo coincida con D1 de `design.md`.
- [x] 1.2 Crear los dominios SQL autónomos y `exceptions.sql` con sólo las excepciones justificadas; verificar con el catálogo Firebird que no existan referencias a dominios, excepciones, generadores ni objetos JK3.
- [x] 1.3 Crear `schema.sql` con tablas, PK, FK, CHECK, UNIQUE e índices para scripts, objetos, hashes, resoluciones, entornos, catálogo cliente, publicaciones y auditorías; verificar las cardinalidades y unicidades contra D2-D4 de `design.md`.
- [x] 1.4 Crear `seed.sql` con DEV, PROD_A y PROD_B, sin conexión ni credenciales; verificar que una segunda ejecución siga la política idempotente documentada y no cree usuarios, roles ni datos JK3.

## 2. Integridad e inmutabilidad SQL

- [x] 2.1 Implementar restricciones para cambio `ALTA`/`MODIFICACION`/`BAJA`, hashes oficiales únicos, sentencias ordenadas, objeto único por script, ejecución única por entorno, operación única por script y auditoría única por operación; verificar cada infracción con una prueba SQL negativa en una base descartable.
- [x] 2.2 Implementar triggers de protección para cabecera, sentencias y auditorías confirmadas, y transición `PENDIENTE → CONSOLIDADA`; verificar mediante DML negativo que no se puedan alterar contenidos oficiales ni revertir/forzar estados de consolidación.
- [x] 2.3 Documentar y aplicar los `GRANT`/`REVOKE` mínimos para que `PUBLIC` no tenga DML de repositorio; verificar desde una conexión sin privilegio que no pueda cambiar información oficial.

## 3. Instalación y documentación

- [x] 3.1 Crear `install.sql` para `isql`, separando directivas de `isql` de SQL e invocando los archivos en el orden de D6; verificar su ejecución íntegra sobre una base Firebird 3/Dialect 3 descartable y que la API no intervenga.
- [x] 3.2 Documentar el diagrama/modelo relacional, las tres dimensiones de estado, autoría JWT, contrato de hashes, inmutabilidad y modificaciones administrativas permitidas; verificar correspondencia con `design.md` y `spec.md`.
- [x] 3.3 Agregar una suite SQL descartable de instalación e integridad que cubra esquema, semillas, ausencia de JK3, restricciones e inmutabilidad; verificar el resultado con `isql` y salida de error esperada en las pruebas negativas.

## 4. Validación del change

- [x] 4.1 Ejecutar `openspec validate migraciones-motor-sql-repositorio --strict` y la suite SQL descartable; registrar resultados y bloqueos reales en la documentación de pruebas.

## Backlog explícito de funcionalidades futuras (fuera de alcance)

- Servicio .NET de publicación con transacción central y rollback integral (tarea anterior 3.2).
- Revalidación/concurrencia con dos conexiones Firebird en el servicio .NET (tarea anterior 3.3).
- Proceso de correlación, consolidación local idempotente y reconciliación distribuida (tarea anterior 3.4); este change sólo deja el registro durable y sus restricciones SQL.
- Consultas funcionales Dapper para catálogos, hashes, scripts y entornos (tarea anterior 4.1).
- Operaciones administrativas expuestas por aplicación para entornos, pendientes y reglas de exclusión (tarea anterior 4.3).
- Nuevos endpoints, contratos SignalR y ejecución de migraciones.

## Workflow follow-up

- Implementar únicamente mediante el flujo OpenSpec de aplicación cuando estas tareas sean aprobadas.
- No archivar este change hasta completar las tareas y su revisión.
