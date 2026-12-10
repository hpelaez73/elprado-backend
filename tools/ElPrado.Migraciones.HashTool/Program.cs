using ElPrado.Migraciones.Api.Authentication;
using ElPrado.Migraciones.HashTool;

if (args.SequenceEqual(new[] { "--verificar-canonicalizacion" }, StringComparer.Ordinal))
{
    var elementos = new[]
    {
        new ElementoCanonico("OBJETO", "", "FUENTE", "SELECT 'a|\\\\b'\r\nFROM RDB$DATABASE"),
        new ElementoCanonico("OBJETO", "", "VACIO", string.Empty),
        new ElementoCanonico("OBJETO", "", "NULO", null, EstadoValorCanonico.Nulo),
        new ElementoCanonico("OBJETO", "", "AUSENTE", null, EstadoValorCanonico.Ausente)
    };
    Console.Out.WriteLine(CanonicalizadorMetadatos.CalcularSha256(elementos));
    return;
}

Console.Error.Write("Credencial: ");
var characters = new List<char>();
for (ConsoleKeyInfo key; (key = Console.ReadKey(intercept: true)).Key != ConsoleKey.Enter;)
{
    if (key.Key == ConsoleKey.Backspace)
    {
        if (characters.Count > 0) characters.RemoveAt(characters.Count - 1);
    }
    else if (!char.IsControl(key.KeyChar)) characters.Add(key.KeyChar);
}
Console.Error.WriteLine();
var buffer = characters.ToArray();
var secret = new string(buffer);
try { Console.Out.WriteLine(Pbkdf2PasswordHasher.Hash(secret)); }
finally { Array.Clear(buffer, 0, buffer.Length); }
