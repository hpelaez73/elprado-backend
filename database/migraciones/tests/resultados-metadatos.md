# Comparación integral de metadatos

El 9 de diciembre de 2026 se compararon las fixtures independientes A y B y
la restaurada desde backup de A, en Firebird `WI-V3.0.10.33601`, dialecto 3,
charset ISO8859_1 y cliente UTF8. `MetadatosFirebirdTests` leyó el inventario
completo, rechazó cualquier objeto `NO_SOPORTADO` y calculó SHA-256 CM1 en
.NET para cada objeto `SOPORTADO`. Los 25 hashes coincidieron en las tres
bases; cubren los ocho tipos soportados.

Además de las variaciones de IDs documentadas en `fixtures/README.md`, en B
se retiraron y recrearon, en orden inverso, los dos índices independientes de
`DET_CONTRATOS`; sus IDs pasaron de 5/6 a 6/5. Se cambió el nombre del cliente
1 en B. Los datos de negocio y el orden físico de creación no cambiaron los
hashes. La prueba se ejecuta con `MIG_TEST_FIXTURE_DIR`, `FB_USER` y
`FB_PASSWORD` configurados en el entorno, por ejemplo:

```powershell
dotnet test tests/ElPrado.Migraciones.Api.Tests/ElPrado.Migraciones.Api.Tests.csproj `
  --filter FullyQualifiedName~MetadatosFirebirdTests --logger 'console;verbosity=detailed'
```

La primera comparación descubrió que una restauración convierte en cero
algunas marcas de catálogo que en una base creada directamente son NULL. Se
normalizaron sólo los indicadores de índice activo, subtipo predeterminado y
nulabilidad de parámetros; los valores estructurales NULL siguen siendo
distintos de ausencia y vacío. La comparación completa posterior pasó.

| Tipo / nombre | SHA-256 CM1 |
|---|---|
| DOMAIN / DM_CANTIDAD | `389fac3d13e4f3c99b8dd0cae63d868a4fcb8382c8d3a7690097881cc4d29601` |
| DOMAIN / DM_CODIGO | `40e3a17033cfae9fbf88e5e326de6ac7cfcd1054cec34e38d49b2246f3bdd7af` |
| DOMAIN / DM_ESTADO | `2faccdf4d74224b0e52205aefd27b42fb3f76b930f39d35db89d5ade6b2eecea` |
| DOMAIN / DM_IMPORTE | `1a5aa40b28792840a205052a88f59a19630a2f18fd7b9502332133bdd1b509e1` |
| DOMAIN / DM_NOMBRE | `63a6244d6b457238c7a1f2fc1305aa009a078ca503aff25cadbc3f1d5e7d5b68` |
| EXCEPTION / EX_CLIENTE_INACTIVO | `654b0d5b3a01f7a23891f17f5b14184ac5867a051324e8c25d38ccd1044d889b` |
| INDEX / IX_CONTRATOS_CLIENTE_FECHA | `7174cbdca38861b86193ba5c8080ebb14d8a051fedaf8b51f1bf496a361a9737` |
| INDEX / IX_DET_CONTRATOS_CONTRATO | `8a8c8520e709ed9ae125fdc43c54cc62dd384f06546a74964927021810547af4` |
| INDEX / IX_DET_CONTRATOS_PRODUCTO | `2c00bcf7f872d8119de1b4ef20ef6859489515bb41d9f150ccb28462cf969b11` |
| PROCEDURE / SP_CONTRATOS_CLIENTE | `62cab0136795ccc6181964601587cc7c59995f5284874244475154290d56a699` |
| PROCEDURE / SP_RECALCULAR_TOTAL_CONTRATO | `3daf9e77939ec723c55e93de395b4b5435631fbfc518373fc2044ac5b4026913` |
| SEQUENCE / SEQ_CLIENTES | `5ad02266b5deb6d6d300c3cbfe8724a8b120e3fddf3c551a55c95f3c5578d127` |
| SEQUENCE / SEQ_CONTRATOS | `2b310a6a573e4e2095645eb62c943c70a6f6ea545152c42d2082fd9bf20abe03` |
| SEQUENCE / SEQ_DET_CONTRATOS | `d035e923facbb0730167dc61940d98e7a0a64526a76444f109d016af0145cf94` |
| SEQUENCE / SEQ_PRODUCTOS | `ebe0e57c5f4468a805c3230edebb6d12279f207d7d931fa1d340b59014a46960` |
| TABLE / CLIENTES | `45a3d6aa1e74907e02e7a035b9e3d7354a5c20dfbe92b51f439300edaf0720eb` |
| TABLE / CONTRATOS | `3484579ad94f583edfb8c1f698a17676a442eee0c6c33b6324eef107b59f79f4` |
| TABLE / DET_CONTRATOS | `0a279804b3d07c2fb394bdea1851f94a74487b19bf0d137b20e5bf134f37163f` |
| TABLE / PRODUCTOS | `179c58bb4a8e6e5ec5fc6bd1746a04082d18635774cf974a03cdf3d0c6ec9eac` |
| TRIGGER / BI_CLIENTES_ID | `e2a019df77984c08495eb49af2fdd54eaad4fc45e7cb15290fd727abb5b326b9` |
| TRIGGER / BI_CONTRATOS_ACTIVO | `d0869047bde2faa71546108f45d720c92fdf030f436c2d4b73fa12209146e782` |
| TRIGGER / BI_CONTRATOS_ID | `63b6025c4815aa2d2036571f9f4921fbe49228888a5c44c64a2d6b6025d8356f` |
| TRIGGER / BI_DET_CONTRATOS_ID | `56f643afc9a75b1932438a6d0505812cd16b3a09fb9fc8b0e54d207c445c808c` |
| TRIGGER / BI_PRODUCTOS_ID | `994c1d1a874208e6d2bd0ae9d65b9e98bf16ee9e696ed77162028e50acc690f6` |
| VIEW / VW_CONTRATOS_CLIENTES | `087b5e233a5a6b2deef3bd2e97ae3f38a0d6d9af1b476c55304efb25fbf47d3c` |
