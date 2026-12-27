CREATE EXCEPTION EX_MIG_CONTENIDO_INMUTABLE 'El contenido de una publicacion confirmada es inmutable';
CREATE EXCEPTION EX_MIG_CONSOLIDACION_INVALIDA 'Transicion de consolidacion invalida';
CREATE EXCEPTION EX_MIG_AUDITORIA_INMUTABLE 'Las auditorias de una publicacion confirmada son inmutables';
CREATE EXCEPTION EX_MIG_HASH_SIN_RESPALDO 'La ultima publicacion del objeto no respalda el cambio del hash oficial';
