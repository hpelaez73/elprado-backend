/* Ejecutar sobre una base SIN baseline, con sólo ../client/install.sql aplicado: todo objeto
   existente lo creó el instalador y debe figurar en SPDB_ES_OBJETO_INTERNO. */
SET BAIL ON;
SET SQL DIALECT 3;
SET NAMES UTF8;
SET TERM ^;
EXECUTE BLOCK AS
DECLARE VARIABLE V_FALTANTES VARCHAR(500);
DECLARE VARIABLE V_INTERNOS INTEGER;
DECLARE VARIABLE V_FUENTE VARCHAR(8000);
BEGIN
  SELECT CAST(LIST(TIPO_OBJETO || ' ' || NOMBRE_OBJETO, ', ') AS VARCHAR(500)) FROM SPDB_LISTAR_OBJETOS_CANONICOS
    WHERE CLASIFICACION <> 'INTERNO' INTO :V_FALTANTES;
  IF (V_FALTANTES IS NOT NULL) THEN
    EXCEPTION EX_MIG_CONFIGURACION 'Objetos instalados fuera del inventario interno: ' || V_FALTANTES;

  /* A la inversa: la lista no conserva nombres que ya no se instalan. Cada nombre y cada uno de los
     seis tipos aparece una vez entre comillas en la fuente del procedimiento. */
  SELECT COUNT(*) FROM SPDB_LISTAR_OBJETOS_CANONICOS INTO :V_INTERNOS;
  SELECT CAST(RDB$PROCEDURE_SOURCE AS VARCHAR(8000)) FROM RDB$PROCEDURES
    WHERE RDB$PROCEDURE_NAME = 'SPDB_ES_OBJETO_INTERNO' INTO :V_FUENTE;
  IF (V_INTERNOS + 6 <> (CHAR_LENGTH(V_FUENTE) - CHAR_LENGTH(REPLACE(V_FUENTE, '''', ''))) / 2) THEN
    EXCEPTION EX_MIG_CONFIGURACION 'El inventario interno nombra objetos que no se instalan';
END^
SET TERM ;^
