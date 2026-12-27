# Propuesta

## Motivo

Los motores SQL central y cliente ya están implementados, pero la evidencia disponible cubre sólo partes aisladas de sus contratos. Antes de habilitar publicación y ejecución de migraciones en .NET se requiere una validación integral, reproducible y no destructiva contra Firebird real que permita decidir GO o NO-GO con evidencia verificable.

## Cambios

- Crear una batería de validación aislada para los motores central y cliente, organizada en las rondas M55A-01 a M55A-30.
- Corregir el charset de almacenamiento de textos generales de ambos motores: deben heredar el charset predeterminado de la base, conservando `ASCII` para SHA-256 y UUID. Esta corrección responde al fallo H07 de claves UTF8 en Firebird 3.
- Registrar matriz trazable, evidencia histórica reutilizada, resultados, hallazgos H01–H06 y criterios objetivos para la decisión GO/NO-GO.
- Definir automatización reproducible para instalación, auditoría, metadatos, concurrencia, rollback y compatibilidad contractual sobre las cuatro bases de prueba autorizadas, sin alterar motores productivos.
- Establecer puntos de control entre rondas; la Fase 0 produce solamente los artefactos de planificación y no ejecuta pruebas de las rondas.

## Capacidades

### Nuevas capacidades

- Ninguna. Este change valida contratos existentes sin introducir comportamiento de producto.

### Capacidades modificadas

- Los motores SQL central y cliente dejan de imponer UTF8 para textos generales; heredan el charset de la base. Los textos técnicos SHA-256 y UUID permanecen ASCII. No se modifica API ni Agent.

## Impacto

Se incorporará la corrección SQL mínima en `database/migraciones/repository/` y `database/migraciones/client/`, más los artefactos de validación bajo `database/migraciones/tests/validacion-integral/` y la documentación OpenSpec. Las ejecuciones autorizadas usarán exclusivamente `MIG_REPOSITORIO`, `MIG_DEV`, `MIG_PROD_A` y `MIG_PROD_B`, o auxiliares descartables cuando una instalación desde cero o una operación destructiva lo requiera. Quedan fuera de alcance la publicación, el ejecutor .NET, la inicialización funcional de baseline, reconciliación, endpoints y cualquier cambio de arquitectura o de código productivo ajeno a esta corrección.
