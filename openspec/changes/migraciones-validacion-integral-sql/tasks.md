# Tareas

## 1. Preparación de validación

- [x] 1.1 Revisar working tree, commit, OpenSpec vigente/archivado, scripts, fixtures y evidencia; verificar que `evidencia-previa.md` distinga evidencia suficiente de pendientes.
- [x] 1.2 Crear el directorio de validación y los documentos de instrucciones, matriz, resultados y hallazgos; verificar que no contengan credenciales ni resultados temporales.
- [x] 1.3 Antes de Ronda 1, verificar Firebird/isql, dialecto, charset, alias/ruta y usuario efectivo de `MIG_REPOSITORIO`, `MIG_DEV`, `MIG_PROD_A` y `MIG_PROD_B`; registrar sólo evidencia sanitizada.
- [x] 1.4 Implementar helpers/scripts aislados de preparación, aserciones y barreras de concurrencia; verificar que rechazan destinos fuera de las cuatro bases autorizadas o parámetros requeridos ausentes.

## 2. Ronda 1 — Instalación, preservación e integridad

- [x] 2.1 M55A-01: ejecutar instalación central reproducible y semillas; verificar catálogo y ausencia JK3/staging.
- [x] 2.1a H07: clasificar charset de almacenamiento, conexión y canonicalización; retirar sólo UTF8/ISO8859_1 de textos generales de ambos motores, conservar ASCII técnico y actualizar OpenSpec/evidencia.
- [x] 2.2 M55A-02: instalar cliente en tres equivalentes; verificar consistencia del motor en cada fixture.
- [x] 2.3 M55A-03: comparar estructura y contenido de negocio antes/después; verificar preservación determinista.
- [x] 2.4 M55A-04: caracterizar reinstalación, error intermedio, AUTODDL/COMMIT/ROLLBACK/BAIL; verificar estado posterior independiente.
- [x] 2.5 M55A-05: verificar baseline pendiente y rechazo de bloqueo; comprobar ausencia de efectos.
- [x] 2.6 M55A-06: validar integridad del repositorio; verificar cada restricción con negativo controlado.
- [x] 2.7 M55A-07: validar integridad referencial cliente; verificar FK/UNIQUE/CHECK y estado posterior.
- [x] 2.8 M55A-08: validar inmutabilidad de publicaciones; reproducir H01 y documentar resultado.
- [x] 2.9 M55A-09: validar idempotencia de operaciones/scripts/semillas; verificar duplicados y repetición permitida.
- [x] 2.10 M55A-10: validar historial, objetos y omisiones; verificar altas, modificaciones y bajas.
- [x] 2.11 M55A-11: validar referencias hash e investigar H06 inicial; verificar independencia e inexistencia.
- [x] 2.12 Registrar resultados, evidencia, limpieza y evaluación provisional de Ronda 1; detenerse para autorización.

## 3. Ronda 2 — Auditoría, exclusiones y metadatos

- [x] 3.1 M55A-12: ejecutar auditoría DDL completa; verificar eventos y contexto para todos los tipos indicados.
- [x] 3.2 M55A-13: ejecutar DDL fallido y rollback; verificar desde conexión nueva ausencia de efectos.
- [x] 3.3 M55A-14: validar exclusiones/descartes e investigar H02; verificar coherencia auditoría-CM1.
- [x] 3.4 M55A-15: validar contextos de sesión; verificar aislamiento, persistencia ante rollback y limpieza.
- [x] 3.5 M55A-16: registrar evidencia CM1 previa y sólo repetir regresión necesaria; verificar 25 hashes de referencia.
- [x] 3.6 M55A-17: validar divergencia y HASH_LOCAL; verificar que DDL directo no lo sobrescribe.
- [x] 3.7 M55A-18: validar clasificación e INTEG_ ambiguo; verificar diagnóstico de no soportados.
- [x] 3.8 Actualizar resultados/hallazgos y evaluación provisional de Ronda 2; detenerse para autorización.

## 4. Ronda 3 — Concurrencia, bloqueos y atomicidad

- [ ] 4.1 M55A-19: ejecutar adquisición concurrente con barrera; verificar solapamiento, un propietario y un evento.
- [ ] 4.2 M55A-20: comprobar persistencia ante desconexión; verificar reconexión y estado durable.
- [ ] 4.3 M55A-21: comprobar liberación con identidad incorrecta; verificar rechazo y ausencia de cambios.
- [ ] 4.4 M55A-22: ejecutar recuperación controlada y rollback; verificar requisitos y evento durable sólo al confirmar.
- [ ] 4.5 M55A-23: ejecutar recuperaciones concurrentes con barrera; verificar exactamente un resultado confirmado.
- [ ] 4.6 M55A-24: validar historia durable/inmutable y H03; verificar privilegios por principal.
- [ ] 4.7 M55A-25: validar atomicidad DDL/historial/hashes; verificar estado desde conexión nueva.
- [ ] 4.8 M55A-26: validar independencia entre bases; verificar bloqueos simultáneos sin interferencia.
- [ ] 4.9 Actualizar resultados/hallazgos y evaluación provisional de Ronda 3; detenerse para autorización.

## 5. Ronda 4 — Compatibilidad contractual central-cliente

- [ ] 5.1 M55A-27: validar identidades de operación, entorno, script y auditoría; verificar H04.
- [ ] 5.2 M55A-28: validar contrato exacto de auditorías; verificar unicidad y conservación de posteriores.
- [ ] 5.3 M55A-29: validar hashes y tipos; verificar charset, longitudes y H05 sin truncamientos.
- [ ] 5.4 M55A-30: simular ALTA/MODIFICACION/BAJA; verificar evolución de hash e investigar H06.
- [ ] 5.5 Actualizar resultados/hallazgos y evaluación provisional de Ronda 4; detenerse para autorización.

## 6. Informe final

- [ ] 6.1 Consolidar commit, infraestructura, bases, evidencia, resultados, limitaciones y riesgos; verificar trazabilidad contra M55A-01 a M55A-30.
- [ ] 6.2 Emitir GO/NO-GO conforme a los criterios acordados; verificar que no haya casos críticos pendientes/bloqueados ni defectos altos/críticos sin resolver para un GO.

## Seguimiento del workflow

- No archivar el change hasta recibir aprobación expresa del resultado final.
