# Canonicalización v1

El motor no calcula SHA-256 dentro de Firebird 3: el Agent futuro serializa los metadatos y calcula `SHA-256` sobre bytes UTF-8. El resultado es hexadecimal ASCII en minúsculas de 64 caracteres.

Cada objeto se representa como registros `CLASE|CAMPO|VALOR\n`, con `CLASE` y `CAMPO` ASCII en mayúsculas. La política del proyecto admite únicamente identificadores sin comillas, en mayúsculas y con guiones bajos para nombres compuestos; se toman sin blancos de relleno y se ordenan ordinalmente por las claves naturales del catálogo. Los valores textuales usan UTF-8; todo `CRLF` o `CR` se convierte a `LF`. Cada valor lleva una etiqueta inequívoca: `N` para NULL, `A` para ausencia y `V` seguido del contenido para un valor presente. Por ejemplo, el texto literal `<NULL>` se representa como `V<NULL>`, distinto de `N`. En el contenido presente, barra inversa, `|` y salto de línea se escapan respectivamente como `\\`, `\|` y `\n`.

Cobertura v1: tablas y columnas (tipo, longitud, precisión, escala, default y nulabilidad), constraints, índices, vistas, procedimientos y parámetros, triggers, dominios, excepciones y secuencias. Una secuencia incluye nombre y atributos de definición, nunca su valor corriente. Un objeto eliminado no tiene hash vigente: `EXISTE_ACTUAL=0` y `HASH_ACTUAL=NULL`.

`HASH_LOCAL` es la referencia aceptada localmente; `HASH_ACTUAL` se recalcula desde el catálogo y `HASH_OFICIAL` es la referencia publicada. Hashes de distinta `VERSION_CANONICALIZACION` no se comparan sin recálculo explícito.
