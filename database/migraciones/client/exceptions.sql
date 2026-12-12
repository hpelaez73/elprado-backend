CREATE EXCEPTION EX_MIG_BLOQUEO_ACTIVO 'La base ya posee un bloqueo de despliegue activo';
CREATE EXCEPTION EX_MIG_BLOQUEO_IDENTIDAD 'La operacion no es propietaria del bloqueo';
CREATE EXCEPTION EX_MIG_CONFIGURACION 'La configuracion singleton del motor es invalida';
CREATE EXCEPTION EX_MIG_BASELINE_PENDIENTE 'La baseline debe inicializarse antes de operar';
CREATE EXCEPTION EX_MIG_TIPO_NO_SOPORTADO 'Tipo de objeto no soportado por el extractor canonico';
CREATE EXCEPTION EX_MIG_CONSTRAINT_AMBIGUA 'No se puede determinar el origen del nombre de constraint';
CREATE EXCEPTION EX_MIG_RECUPERACION_INVALIDA 'La recuperacion requiere identidad, autor, motivo y evidencia';
CREATE EXCEPTION EX_MIG_HISTORIAL_INMUTABLE 'El historial de bloqueos es inmutable';
