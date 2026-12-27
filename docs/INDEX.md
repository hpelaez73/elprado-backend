# Índice de documentación

## Arquitectura y convenciones

- [Visión general de arquitectura](architecture/overview.md): proyectos, límites y tecnologías confirmadas.
- [ADR](adr/README.md): decisiones arquitectónicas globales aceptadas y propuestas.
- [Changelog documental](CHANGELOG.md): altas y cambios de la documentación compartida.

## Funcionalidades y operación

- [Roadmap de estadísticas de parcelas](roadmap-estadisticas.md): trabajo planificado de la rama actual.
- [Operación de estadísticas de parcelas](estadisticas-parcelas-operacion.md): contexto operativo y verificaciones.
- [Diagnóstico de estadísticas de inhumaciones](estadisticas-inhumaciones-diagnostico.md): antecedentes técnicos del dominio.
- [Propuestas API MCP v2](mcp-api-v2-propuestas.md): contrato y análisis de esa fachada.
- [Configuración y rotación Firebird](seguridad-firebird-rotacion-runbook.md): variables externas, validación en Desarrollo y procedimiento operativo de rotación.

## Especificaciones

Las especificaciones nuevas siguen SDD en `specs/<numero>-<feature>/` y requieren aprobación antes de implementar. Los documentos de `openspec/specs/` y `openspec/changes/archive/` son antecedentes retenidos de OpenSpec, no el flujo principal para desarrollos nuevos.
