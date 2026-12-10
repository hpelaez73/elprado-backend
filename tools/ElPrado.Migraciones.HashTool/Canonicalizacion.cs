using System.Security.Cryptography;
using System.Text;

namespace ElPrado.Migraciones.HashTool;

public enum EstadoValorCanonico
{
    Presente,
    Nulo,
    Ausente
}

public sealed record ElementoCanonico(
    string Seccion,
    string Clave,
    string Propiedad,
    string? Valor,
    EstadoValorCanonico EstadoValor = EstadoValorCanonico.Presente);

public static class CanonicalizadorMetadatos
{
    public const string Version = "CM1";

    public static byte[] Serializar(IEnumerable<ElementoCanonico> elementos)
    {
        ArgumentNullException.ThrowIfNull(elementos);

        var normalizados = elementos
            .Select(Normalizar)
            .OrderBy(e => e.Seccion, StringComparer.Ordinal)
            .ThenBy(e => e.Clave, StringComparer.Ordinal)
            .ThenBy(e => e.Propiedad, StringComparer.Ordinal)
            .ToArray();

        if (normalizados.GroupBy(e => (e.Seccion, e.Clave, e.Propiedad)).Any(g => g.Count() != 1))
            throw new ArgumentException("Cada combinación SECCION/CLAVE/PROPIEDAD debe ser única.", nameof(elementos));

        using var stream = new MemoryStream();
        EscribirAscii(stream, Version + "\n");
        foreach (var elemento in normalizados)
        {
            EscribirCampo(stream, 'S', elemento.Seccion);
            EscribirCampo(stream, 'K', elemento.Clave);
            EscribirCampo(stream, 'P', elemento.Propiedad);
            EscribirValor(stream, elemento.EstadoValor, elemento.Valor);
            EscribirAscii(stream, "\n");
        }

        return stream.ToArray();
    }

    public static string CalcularSha256(IEnumerable<ElementoCanonico> elementos) =>
        Convert.ToHexString(SHA256.HashData(Serializar(elementos))).ToLowerInvariant();

    private static ElementoCanonico Normalizar(ElementoCanonico elemento)
    {
        ArgumentNullException.ThrowIfNull(elemento);
        if (elemento.EstadoValor == EstadoValorCanonico.Presente && elemento.Valor is null)
            throw new ArgumentException("Un valor presente no puede ser NULL.", nameof(elemento));
        if (elemento.EstadoValor != EstadoValorCanonico.Presente && elemento.Valor is not null)
            throw new ArgumentException("NULL y ausencia no admiten contenido.", nameof(elemento));

        return elemento with
        {
            Seccion = NormalizarSaltos(elemento.Seccion),
            Clave = NormalizarSaltos(elemento.Clave),
            Propiedad = NormalizarSaltos(elemento.Propiedad),
            Valor = elemento.Valor is null ? null : NormalizarSaltos(elemento.Valor)
        };
    }

    private static string NormalizarSaltos(string valor) =>
        (valor ?? throw new ArgumentNullException(nameof(valor)))
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace("\r", "\n", StringComparison.Ordinal);

    private static void EscribirCampo(Stream stream, char etiqueta, string valor)
    {
        var bytes = Encoding.UTF8.GetBytes(valor);
        EscribirAscii(stream, $"{etiqueta}:{bytes.Length}:");
        stream.Write(bytes);
    }

    private static void EscribirValor(Stream stream, EstadoValorCanonico estado, string? valor)
    {
        switch (estado)
        {
            case EstadoValorCanonico.Nulo:
                EscribirAscii(stream, "V:N");
                break;
            case EstadoValorCanonico.Ausente:
                EscribirAscii(stream, "V:A");
                break;
            case EstadoValorCanonico.Presente:
                EscribirCampo(stream, 'V', valor!);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(estado));
        }
    }

    private static void EscribirAscii(Stream stream, string valor) =>
        stream.Write(Encoding.ASCII.GetBytes(valor));
}
