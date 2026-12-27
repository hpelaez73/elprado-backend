/* Ejecutar con isql, desde database/migraciones/tests o ajustando las rutas INPUT. */
SET SQL DIALECT 3;
SET NAMES UTF8;
INPUT ../client/domains.sql;
INPUT ../client/exceptions.sql;
INPUT ../client/schema.sql;
INPUT ../client/procedures.sql;
INPUT ../client/triggers.sql;
INPUT ../client/seed.sql;
INPUT ../client/grants.sql;
COMMIT;
