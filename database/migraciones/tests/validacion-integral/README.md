# Validación integral SQL (M55A)

Este directorio contiene el plan y la evidencia de la validación integral de los motores SQL central y cliente. **La Fase 0 no ejecuta pruebas.** No ejecute una ronda sin autorización explícita del solicitante.

## Seguridad y preparación

1. Registrar el commit con `git rev-parse HEAD` y la versión `isql -z`.
2. Verificar Dialect 3, charset, alias/ruta y usuario efectivo sin imprimir la cadena de conexión ni contraseña.
3. Usar exclusivamente `MIG_REPOSITORIO`, `MIG_DEV`, `MIG_PROD_A` y `MIG_PROD_B`, verificando que su ruta física está bajo `database/`. Rechazar cualquier otro destino, incluido `mcp-desarrollo`.
4. Se permiten DML, DDL, transacciones, rollback, bloqueos, recuperaciones y objetos de prueba sobre esas cuatro bases. Solicitar autorización antes de eliminar, sobrescribir o recrear una FDB; usar auxiliares descartables sólo si una instalación desde cero lo exige.
5. Usar MCP para preflight, inspección y diagnóstico; `isql` para scripts reproducibles y .NET para transacciones y concurrencia. La certificación no debe depender de MCP.
6. Guardar evidencia sanitizada fuera del repositorio y referenciarla desde `resultados.md`.

## Orden autorizado

- Ronda 1: M55A-01 a M55A-11.
- Ronda 2: M55A-12 a M55A-18.
- Ronda 3: M55A-19 a M55A-26.
- Ronda 4: M55A-27 a M55A-30.

Consulte [matriz-pruebas.md](matriz-pruebas.md), [evidencia-previa.md](evidencia-previa.md), [resultados.md](resultados.md) y [hallazgos.md](hallazgos.md). Los scripts futuros y helpers de barrera permanecerán en este directorio y no en los motores productivos.
