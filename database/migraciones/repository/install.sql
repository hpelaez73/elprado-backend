/* Directivas de isql: estas líneas no son SQL de Firebird. */
SET SQL DIALECT 3;
SET NAMES UTF8;

/* Directivas INPUT de isql: el orden es parte del contrato de instalación. */
INPUT ../repository/domains.sql;
INPUT ../repository/exceptions.sql;
INPUT ../repository/schema.sql;
INPUT ../repository/triggers.sql;
INPUT ../repository/seed.sql;

/* Directiva de isql: confirma toda la instalación. */
COMMIT;
