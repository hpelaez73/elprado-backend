CREATE EXCEPTION EX_MIG_BLOQUEO_ACTIVO 'La base ya posee un bloqueo de despliegue activo';
CREATE EXCEPTION EX_MIG_BLOQUEO_IDENTIDAD 'La operacion no es propietaria del bloqueo';
CREATE EXCEPTION EX_MIG_CONFIGURACION 'La configuracion singleton del motor es invalida';
CREATE EXCEPTION EX_MIG_BASELINE_PENDIENTE 'La baseline debe inicializarse antes de operar';
