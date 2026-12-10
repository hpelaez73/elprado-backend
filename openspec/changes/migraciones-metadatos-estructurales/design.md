# Diseño

## Contexto

El motor cliente dispone de un enumerador provisional y un borrador comentado de extracción en `database/migraciones/client/procedures.sql`; no son evidencia de cobertura ni de hashes validados. `SPDB_CREAR_HASH_OBJETO` de `D:/Desarrollo/Jakemate/FirebirdMigraciones/sql/migraciones-cliente.sql` aporta consultas de referencia, pero usa `HASH()` Firebird y omite atributos requeridos. Las pruebas anteriores se hicieron parcialmente sobre Firebird 3.0.10.

## Objetivos / no objetivos

**Objetivos:** implementar la extracción determinista y verificar cada tipo incrementalmente en Firebird 3.0.10, Dialect 3 y bases ISO8859_1. El SQL expone datos; una herramienta .NET los serializa y calcula SHA-256 UTF-8.

**No objetivos:** UDF, alteración del contrato central, servicios funcionales del Agent, publicación, consolidación y reconciliación. No se crea otro proyecto .NET sin justificación y aprobación.

## Decisiones

### Límites y propiedad

Este change es el único responsable de `SPDB_LISTAR_OBJETOS_CANONICOS`, `SPDB_ELEMENTOS_OBJETO`, `canonicalizacion.md`, herramienta auxiliar estructural y sus pruebas. Se reutiliza y completa el borrador en `procedures.sql`; no se crean copias de los procedimientos. El change del motor mantiene sus otros procedimientos, `install.sql` y pruebas propias, y espera a que este change entregue y verifique la integración en la instalación existente. Si se requiere editar `install.sql` para integrar la entrega, esa edición de integración pertenece exclusivamente a este change; el motor no modifica simultáneamente esas líneas.

### Inventario y ausencia

No basta `RDB$SYSTEM_FLAG = 0`: contrastar catálogos y dependencias para distinguir dominios implícitos, índices de constraints y generadores identity. Los componentes implícitos se representan dentro de su propietario; no se anuncian como objetos de negocio independientes. Identificar los objetos propios del motor por inventario explícito, no excluir todo un prefijo de negocio. Aplicar reglas locales de exclusión de forma documentada y diagnosticable. Un tipo de negocio no soportado produce diagnóstico identificable y bloquea declarar completo el inventario; ausencia de objeto produce hash NULL, distinto de tipo no soportado. Definir y probar el mecanismo concreto de diagnóstico en la primera etapa.

### Elementos y serialización

`SPDB_ELEMENTOS_OBJETO` recibe tipo y nombre y devuelve filas `SECCION`, `CLAVE`, `PROPIEDAD`, `VALOR`; el consumidor las reúne en un array. Las claves distinguen cada elemento y su orden estructural. El contrato definitivo de `canonicalizacion.md` debe especificar la serialización de los cuatro campos, orden ordinal estable, UTF-8, LF, delimitación/escapes sin colisiones y etiquetas distintas para NULL, ausencia y vacío. Las fuentes SQL conservan contenido salvo normalización CRLF/CR a LF. Nombres de usuario siguen la política de identificadores sin comillas, mayúsculas y guiones bajos.

Las propiedades se extraen de catálogos `RDB$` y se documentan por tipo antes de codificar. Identificadores físicos, estadísticas, datos y valores corrientes de secuencias no integran el hash. Para `RDB$FIELD_SOURCE`, distinguir dominio explícito, cuyo nombre se preserva, del implícito, cuya definición se serializa sin su nombre generado; aplicar igual criterio a columnas y parámetros. Constraints e índices generados requieren identificar su origen y serializar su estructura y orden sin nombres automáticos; nombres explícitos se preservan. Los criterios exactos se contrastarán con catálogos y fixtures de Firebird 3 antes de congelar v1; si no pueden distinguirse sin ambigüedad, informar incompatibilidad y no certificar equivalencia.

### Herramienta y validación

`ElPrado.Migraciones.HashTool` existe, pero su `Program.cs` actual pide una credencial y usa `Pbkdf2PasswordHasher`: no calcula hashes estructurales. Evaluar una extensión que conserve su interfaz y seguridad, o una herramienta de pruebas .NET existente; documentar la elección. Un proyecto nuevo requiere aprobación. Las pruebas usan fixtures ISO8859_1 en Firebird 3.0.10, tanto creadas independientemente como desde backup/restauración, con resultados y versión exacta registrados. Cada tipo avanza sólo tras compilar y pasar igualdad, cambio, rollback, DROP y variación de IDs internos donde corresponda.

## Riesgos / compensaciones

- [Catálogos ambiguos sobre nombres generados] → comprobar origen con DDL independiente y fallar explícitamente si no se puede distinguir.
- [Normalizar SQL altera semántica] → limitar normalización a finales de línea y probar literales, comentarios y textos largos.
- [Charset o BLOB pierden información] → pruebas ISO8859_1, UTF-8 y fuentes largas.
- [Herramienta de contraseñas se reutiliza incorrectamente] → preservar su comportamiento y separar explícitamente el modo de prueba estructural.
- [Dos changes editan el mismo script] → propiedad exclusiva de extracción e integración durante este change; coordinación antes de retomar el motor.

## Plan de integración

1. Revisar inventario y definir el contrato y diagnóstico antes de implementar cada tipo.
2. Completar y verificar cada tipo en el orden de tareas; no certificar funciones incompletas ni modificar bases operativas.
3. Integrar los procedimientos terminados en el instalador cliente existente, sin duplicarlos; ejecutar instalación y pruebas descartables completas.
4. Entregar evidencia al change del motor, que retoma sus tareas pendientes. Ante falla, conservar baseline y auditoría existentes y no habilitar el uso de hashes sin validación; no desplegar automáticamente.
