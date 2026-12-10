# Canonicalización v1

El motor no calcula SHA-256 dentro de Firebird 3: la herramienta auxiliar y el
Agent futuro serializan los metadatos y calculan `SHA-256` sobre bytes UTF-8.
El resultado es hexadecimal ASCII en minúsculas de 64 caracteres.

La versión `CM1` comienza con los bytes ASCII `CM1\n`. Cada elemento contiene,
en ese orden, `SECCION`, `CLAVE`, `PROPIEDAD` y `VALOR`, y se escribe como:

```text
S:<bytes-utf8>:<SECCION>K:<bytes-utf8>:<CLAVE>P:<bytes-utf8>:<PROPIEDAD>V:<estado o bytes>\n
```

`S`, `K`, `P` y un valor presente usan la longitud decimal de sus bytes UTF-8,
por lo que no necesitan escapes y cualquier literal, delimitador o salto de
línea conserva su significado. `V:N` representa `NULL`, `V:A` ausencia y
`V:0:` la cadena vacía; los tres casos producen bytes diferentes. Los
elementos se ordenan ordinalmente por `SECCION`, `CLAVE`, `PROPIEDAD`, y una
combinación repetida es inválida. Antes de serializar, `CRLF` y `CR` se
normalizan a `LF`, sin modificar espacios, tabulaciones, mayúsculas ni otros
caracteres.

La extracción traduce al valor lógico cero los indicadores de catálogo que
Firebird representa indistintamente como NULL o cero para índice activo,
subtipo de campo predeterminado y nulabilidad de parámetros. La restauración
de backup puede cambiar esas marcas sin cambiar la estructura. Esta conversión
se limita a esos indicadores: no transforma valores de usuario, defaults ni
fuentes SQL, y no cambia la distinción de NULL, ausencia y vacío de CM1.

Por ejemplo, un único elemento con sección `OBJETO`, clave vacía, propiedad
`TIPO` y valor `EXCEPTION` se representa con los siguientes caracteres; `\n`
denota un único byte LF, no dos caracteres literales:

```text
CM1\nS:6:OBJETOK:0:P:4:TIPOV:9:EXCEPTION\n
```

Sus bytes UTF-8 tienen SHA-256
`4dcb82ed369fc26231a658bb6ae2b33c9f1e5e7cfd181770d84f3f66e3ad497f`.

El vector de referencia de la herramienta (`--verificar-canonicalizacion`)
contiene una fuente con `a|\\b` y `CRLF`, además de un valor vacío, uno `NULL`
y uno ausente. Su hash `CM1` es
`ea36184bd560ee2d523adf6fec20e02a78a9bb42cc436e7e4d228f9a6c0da3ef`.

Cobertura v1: tablas y columnas (tipo, dominio, longitud, precisión, escala,
default, nulabilidad, charset, collation, identidad y expresiones calculadas),
constraints PK/FK/UNIQUE/CHECK, índices, vistas, procedimientos y parámetros,
triggers, dominios, excepciones y secuencias. Una secuencia incluye nombre y
atributos de definición, nunca su valor corriente. Se preservan posiciones,
nombres explícitos y expresiones; no se serializan IDs físicos, nombres de
dominios o secuencias implícitos, estadísticas ni datos. El detalle de
catálogos y pruebas está en [inventario-metadatos.md](inventario-metadatos.md).

El enumerador devuelve `SOPORTADO`, `INTERNO`, `EXCLUIDO` o `NO_SOPORTADO`
y un motivo cuando corresponde. El consumidor debe leer el inventario completo
y rechazar la certificación ante cualquier `NO_SOPORTADO`; un objeto excluido
no debe convertirse en ausencia ni recibir un hash. Los objetos internos del
motor se identifican por inventario explícito. Las reglas locales activas y
descartes se informan como exclusiones; no se excluye un prefijo genérico de
negocio. Funciones, paquetes, filtros, collations de usuario, relaciones de
tipo no soportado y rutinas externas reciben diagnóstico explícito.

Una constraint `INTEG_` seguida sólo de dígitos es ambigua: Firebird 3 no
permite distinguir si ese nombre fue generado o asignado explícitamente. La
tabla se clasifica como `NO_SOPORTADO` y el extractor lanza
`EX_MIG_CONSTRAINT_AMBIGUA` antes de emitir filas, también cuando la constraint
ambigua es el destino de una FK. No se certifica equivalencia para ese caso.
Los identificadores de negocio siguen la política de nombres sin comillas,
mayúsculas y guiones bajos; los nombres físicos `RDB$...` se reservan para
componentes internos.

Un objeto soportado eliminado o ausente no devuelve elementos y no tiene hash
vigente: `EXISTE_ACTUAL=0` y `HASH_ACTUAL=NULL`. Esto no es un elemento con
valor ausente (`V:A`), NULL (`V:N`) o vacío (`V:0:`). El consumidor sólo
calcula el hash tras leer todos los elementos sin excepción; cualquier error
de extracción invalida los resultados parciales.

`HASH_LOCAL` es la referencia aceptada localmente; `HASH_ACTUAL` se recalcula desde el catálogo y `HASH_OFICIAL` es la referencia publicada. Hashes de distinta `VERSION_CANONICALIZACION` no se comparan sin recálculo explícito.
