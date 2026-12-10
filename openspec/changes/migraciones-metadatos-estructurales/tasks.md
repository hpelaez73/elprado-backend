# Tareas

Cada tipo se inicia sólo cuando el anterior esté completo y sus pruebas sean satisfactorias. Para cada tipo, documentar propiedades y catálogos `RDB$`, contrato y resultados; compilar en Firebird 3.0.10 y verificar igualdad de hashes entre bases independientes y restauradas, cambio relevante, rollback, DROP/ausencia e independencia de identificadores internos cuando corresponda. Nunca marcar cobertura parcial como terminada.

## 1. Preparación y enumeración

- [x] 1.1 Revisar `SPDB_CREAR_HASH_OBJETO` y el borrador cliente, inventariar limitaciones y fuentes `RDB$`; documentar las diferencias frente a la cobertura requerida.
- [x] 1.2 Evaluar `ElPrado.Migraciones.HashTool` (actualmente PBKDF2 de credenciales) y otra infraestructura .NET existente; documentar elección que preserve su comportamiento y obtener aprobación antes de crear otro proyecto.
- [x] 1.3 Definir y probar en la herramienta auxiliar serialización versionada de `SECCION`, `CLAVE`, `PROPIEDAD`, `VALOR`, SHA-256 UTF-8 y representación diferenciada de NULL, ausencia, vacío, escapes y literales; verificar vectores y CRLF/LF sin pérdida semántica.
- [x] 1.4 Crear fixtures Firebird 3.0.10 ISO8859_1 descartables, dos creadas independientemente y otra restaurada de backup; registrar comandos, versión y diferencias de identificadores internos sin credenciales.
- [x] 1.5 Revisar e implementar `SPDB_LISTAR_OBJETOS_CANONICOS`: clasificar dominios implícitos, índices de constraints, secuencias identity, objetos del motor y exclusiones; comprobar inventario estable, tratamiento explícito de tipos de negocio no soportados y compilación Firebird 3.

## 2. Excepciones

- [x] 2.1 Inventariar propiedades y catálogos, definir contrato de excepciones e implementar extracción; verificar compilación, igualdad, cambio, rollback, DROP y variación de IDs, con mensajes ISO8859_1 y largos; registrar resultados.

## 3. Secuencias

- [x] 3.1 Inventariar y documentar definición de secuencias e implementar extracción; verificar matriz común de igualdad/cambio/rollback/DROP/IDs y que cambiar el valor corriente no cambie el hash; registrar resultados.

## 4. Dominios

- [x] 4.1 Inventariar atributos `RDB$FIELDS` e implementar dominios; verificar matriz común más default, validación, nulabilidad, charset, collation, longitud, precisión y escala; registrar resultados.

## 5. Triggers

- [x] 5.1 Inventariar fuente, evento, relación, estado y posición e implementar triggers; verificar matriz común, fuentes largas e ISO8859_1 y normalización CRLF/LF; registrar resultados.

## 6. Índices

- [x] 6.1 Definir propiedades y nombres explícitos o generados e implementar índices y segmentos; verificar matriz común, orden compuesto, unicidad, índice por expresión y exclusión de estadísticas; registrar resultados.

## 7. Vistas

- [x] 7.1 Inventariar metadatos y fuente e implementar vistas; verificar matriz común, orden, textos largos, charset y CRLF/LF; registrar resultados.

## 8. Procedimientos y parámetros

- [x] 8.1 Inventariar fuente, parámetros de entrada/salida y atributos de tipo; distinguir dominios explícitos de `RDB$FIELD_SOURCE` generado, implementar extracción y verificar matriz común, orden, tipos, textos largos, charset y saltos; registrar resultados.

## 9. Tablas, columnas y constraints

- [x] 9.1 Inventariar catálogos y distinguir dominios explícitos e implícitos, nombres explícitos y generados de constraints e índices; documentar representación y probar fixtures con IDs diferentes.
- [x] 9.2 Implementar columnas, atributos de tipo, defaults, nulabilidad, charset, collation y columnas calculadas; verificar matriz común y cambios específicos de cada atributo, incluidos NULL y vacío; registrar resultados.
- [x] 9.3 Implementar constraints PK/FK simples y compuestas, UNIQUE y CHECK, con orden, destino, reglas y expresiones; verificar matriz común, nombres explícitos frente a generados y cambios de cada tipo; registrar resultados.

## 10. Integración

- [x] 10.1 Completar `canonicalizacion.md` con cuatro componentes, formato inequívoco, cobertura y política de exclusiones; verificar ejemplos reproducibles y reglas para ausencias y tipos no soportados.
- [x] 10.2 Integrar los procedimientos terminados una sola vez en el instalador existente y ejecutar la suite completa `isql` con `SET BAIL ON`; verificar preservación de baseline y transferencia de resultados al change del motor.
- [x] 10.3 Ejecutar comparación completa entre fixtures independientes y restauradas para todos los tipos, variando orden de creación, IDs físicos y datos; registrar versión exacta de Firebird, hashes y resultados reales.

## Workflow follow-up

- Tras completar y verificar este change, retomar `migraciones-motor-sql-cliente`; no archivar ninguno automáticamente.
