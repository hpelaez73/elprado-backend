# ADR-0001: Identidad Firebird administrativa compartida

- **Estado:** Aceptado
- **Fecha:** 2026-12-27
- **Ámbito:** ElPrado.WebApi, ElPrado.McpApi, ElPrado.Workers, Afip.WebApi y aplicaciones Delphi
- **Issue:** N/A
- **OpenSpec:** `001-remediacion-criticos-seguridad`

## Contexto

Las aplicaciones web y Delphi se conectan a la misma base Firebird. La auditoría detectó credenciales de base versionadas y uso de una identidad con privilegios amplios. Separar cuentas por servicio exige gestionar más identidades, grants y rotaciones en una operación mantenida por una sola persona.

## Decisión

El responsable decidió usar una única identidad Firebird con privilegios administrativos en todas las aplicaciones web y Delphi. No se exige mínimo privilegio ni segregación de cuentas por servicio en la spec `001-remediacion-criticos-seguridad`.

La decisión no obliga a usar la cuenta integrada `SYSDBA`; la identidad concreta se administra fuera del repositorio. Sus valores deben inyectarse como secretos externos y no almacenarse en archivos versionados.

## Alternativas

- **Una identidad distinta por servicio con grants mínimos:** descartada por el costo operativo de administrar varias cuentas en un entorno individual.
- **Una identidad de solo lectura para algunos procesos:** descartada por ahora porque Workers, AFIP y las APIs realizan escrituras necesarias para sus operaciones.

## Consecuencias

- Simplifica la configuración de las aplicaciones web y Delphi al compartir credencial y ciclo de rotación.
- La credencial compartida tiene privilegios administrativos y puede permitir cambios amplios si se expone o compromete.
- No hay aislamiento de impacto entre WebApi, McpApi, Workers, Afip.WebApi y Delphi a nivel de identidad Firebird.
- La configuración externa, la rotación de credenciales previamente expuestas y la validación exclusiva en Desarrollo siguen siendo necesarias. Producción requiere autorización y ventana operativa.
- Cambiar a identidades separadas o mínimo privilegio requiere una nueva decisión explícita.

## Referencias

- `specs/001-remediacion-criticos-seguridad/spec.md` — RF-10 y T-07.
- `docs/seguridad-firebird-rotacion-runbook.md` — provisión externa, validación y rotación.
