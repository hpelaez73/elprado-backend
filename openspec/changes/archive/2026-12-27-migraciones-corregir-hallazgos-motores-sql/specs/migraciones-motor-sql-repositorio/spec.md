# Spec Delta

## ADDED Requirements

### Requirement: Evolución respaldada del hash oficial
El repositorio SHALL permitir crear, cambiar o eliminar el hash oficial vigente de un objeto sólo cuando la última publicación que lo incluye declara exactamente esa transición. SHALL rechazar cualquier otra transición sin alterar el hash vigente ni el historial.

#### Scenario: Alta publicada
- **WHEN** la última publicación del objeto declara un ALTA y se registra su hash resultante como vigente
- **THEN** el repositorio acepta el hash y lo asocia al script publicado

#### Scenario: Modificación publicada
- **WHEN** la última publicación del objeto declara una MODIFICACION cuyo hash anterior es el vigente y se registra su hash resultante
- **THEN** el hash vigente pasa al resultante y queda asociado al nuevo script

#### Scenario: Baja publicada
- **WHEN** la última publicación del objeto declara una BAJA cuyo hash anterior es el vigente y se elimina el hash
- **THEN** el objeto queda sin hash oficial vigente y su historial de cambios se conserva

#### Scenario: Transición sin respaldo
- **WHEN** se intenta cambiar o eliminar un hash vigente sin publicación que lo respalde, con un hash distinto del declarado o con un script no publicado
- **THEN** el repositorio rechaza la operación y conserva el hash vigente

#### Scenario: Reutilización de una publicación anterior
- **WHEN** se intenta aplicar la transición de una publicación que ya no es la última del objeto
- **THEN** el repositorio rechaza la operación aunque el hash anterior coincida

### Requirement: Sellado de la publicación confirmada
El repositorio SHALL aceptar las auditorías de una publicación únicamente en la transacción que la crea. Una vez confirmada, SHALL rechazar auditorías nuevas aunque siga `PENDIENTE` de consolidación, y SHALL impedir que un detalle entre o salga de un script publicado. El contenido confirmado SHALL ser el que veía la transacción que publica, aunque otras transacciones escriban al mismo tiempo.

#### Scenario: Auditorías junto con la publicación
- **WHEN** una transacción crea la publicación y registra sus auditorías antes de confirmar
- **THEN** el repositorio conserva exactamente las auditorías registradas

#### Scenario: Auditoría posterior a la confirmación
- **WHEN** otra transacción intenta agregar una auditoría a una publicación `PENDIENTE` o `CONSOLIDADA`
- **THEN** el repositorio la rechaza y conserva el conjunto original

#### Scenario: Traslado de un detalle publicado
- **WHEN** se intenta reasignar un detalle desde un script publicado a otro no publicado, o a la inversa
- **THEN** el repositorio rechaza la operación y ambos scripts conservan sus detalles

#### Scenario: Escritura simultánea con la publicación
- **WHEN** una transacción que no ve la publicación, por haber empezado antes o porque aún no se confirmó, intenta cambiar la cabecera o los detalles del script
- **THEN** el repositorio rechaza la escritura y el script publicado conserva su contenido

#### Scenario: Publicación con una escritura en curso
- **WHEN** se publica un script mientras otra transacción tiene cambios sin confirmar en su cabecera o sus detalles
- **THEN** la publicación se rechaza, o espera e incluye esos cambios, pero nunca se confirma con un contenido distinto del que veía

### Requirement: Identidad inequívoca de auditoría de origen
El repositorio SHALL identificar cada auditoría de origen con el mismo valor entero positivo que la identifica en la base cliente. SHALL rechazar valores ausentes, no numéricos, cero o negativos, y una misma auditoría SHALL figurar una sola vez por operación.

#### Scenario: Correspondencia con el cliente
- **WHEN** se publica una auditoría local
- **THEN** su identificador central es igual al local sin conversión textual ambigua

#### Scenario: Variantes del mismo identificador
- **WHEN** se intenta registrar en la misma operación un identificador escrito de otra forma, como `01` o `+1` si ya existe `1`
- **THEN** el repositorio lo reconoce como repetido y lo rechaza

#### Scenario: Identificador inválido
- **WHEN** se recibe un identificador vacío, no numérico, cero o negativo
- **THEN** el repositorio lo rechaza

### Requirement: Identidad canónica de operación central
El repositorio SHALL aceptar como identidad de operación sólo un UUID hexadecimal en minúsculas con formato 8-4-4-4-12. SHALL rechazar otras representaciones sin normalizarlas.

#### Scenario: UUID canónico
- **WHEN** una publicación usa un UUID en minúsculas con el formato exigido
- **THEN** el repositorio la acepta si la operación no existe

#### Scenario: Representación no canónica
- **WHEN** el UUID contiene mayúsculas, caracteres no hexadecimales o guiones en otra posición
- **THEN** el repositorio rechaza la publicación
