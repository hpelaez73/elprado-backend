using System.Text;
using ElPrado.Migraciones.HashTool;
using Xunit;

namespace ElPrado.Migraciones.Api.Tests;

public sealed class CanonicalizadorMetadatosTests
{
    [Fact]
    public void Serializa_los_cuatro_componentes_con_longitudes_utf8_y_orden_ordinal()
    {
        var bytes = CanonicalizadorMetadatos.Serializar(new[]
        {
            new ElementoCanonico("Z", "", "P", "á|\\\\\n"),
            new ElementoCanonico("A", "K", "P", "")
        });

        Assert.Equal("CM1\nS:1:A K:1:K P:1:P V:0:\nS:1:Z K:0: P:1:P V:6:á|\\\\\n\n".Replace(" ", ""), Encoding.UTF8.GetString(bytes));
    }

    [Fact]
    public void Distingue_nulo_ausencia_vacio_y_literal_reservado()
    {
        string Hash(EstadoValorCanonico estado, string? valor) => CanonicalizadorMetadatos.CalcularSha256(
            new[] { new ElementoCanonico("OBJETO", "", "VALOR", valor, estado) });

        var hashes = new[]
        {
            Hash(EstadoValorCanonico.Nulo, null),
            Hash(EstadoValorCanonico.Ausente, null),
            Hash(EstadoValorCanonico.Presente, string.Empty),
            Hash(EstadoValorCanonico.Presente, "N")
        };

        Assert.Equal(4, hashes.Distinct(StringComparer.Ordinal).Count());
        Assert.All(hashes, hash => Assert.Matches("^[0-9a-f]{64}$", hash));
    }

    [Fact]
    public void Calcula_el_vector_sha256_cm1_de_referencia()
    {
        var elementos = new[]
        {
            new ElementoCanonico("OBJETO", "", "FUENTE", "SELECT 'a|\\\\b'\r\nFROM RDB$DATABASE"),
            new ElementoCanonico("OBJETO", "", "VACIO", string.Empty),
            new ElementoCanonico("OBJETO", "", "NULO", null, EstadoValorCanonico.Nulo),
            new ElementoCanonico("OBJETO", "", "AUSENTE", null, EstadoValorCanonico.Ausente)
        };

        Assert.Equal(
            "ea36184bd560ee2d523adf6fec20e02a78a9bb42cc436e7e4d228f9a6c0da3ef",
            CanonicalizadorMetadatos.CalcularSha256(elementos));
    }

    [Fact]
    public void Calcula_el_vector_minimo_documentado()
    {
        var elementos = new[] { new ElementoCanonico("OBJETO", "", "TIPO", "EXCEPTION") };
        Assert.Equal("4dcb82ed369fc26231a658bb6ae2b33c9f1e5e7cfd181770d84f3f66e3ad497f",
            CanonicalizadorMetadatos.CalcularSha256(elementos));
    }

    [Fact]
    public void Normaliza_solo_los_finales_de_linea()
    {
        var lf = new[] { new ElementoCanonico("OBJETO", "", "FUENTE", "SELECT  A\nFROM T") };
        var crlf = new[] { new ElementoCanonico("OBJETO", "", "FUENTE", "SELECT  A\r\nFROM T") };
        var distinto = new[] { new ElementoCanonico("OBJETO", "", "FUENTE", "SELECT A\nFROM T") };

        Assert.Equal(CanonicalizadorMetadatos.CalcularSha256(lf), CanonicalizadorMetadatos.CalcularSha256(crlf));
        Assert.NotEqual(CanonicalizadorMetadatos.CalcularSha256(lf), CanonicalizadorMetadatos.CalcularSha256(distinto));
    }
}
