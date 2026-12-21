using System.Text.Json.Serialization;

namespace ElPrado.Dto.Dtos;

public sealed class DtoEstadisticasInhumacionesResumen
{
    [JsonPropertyName("desde")]
    public string Desde { get; set; } = string.Empty;

    [JsonPropertyName("hasta")]
    public string Hasta { get; set; } = string.Empty;

    [JsonPropertyName("inhumaciones")]
    public int Inhumaciones { get; set; }

    [JsonPropertyName("exhumaciones")]
    public int Exhumaciones { get; set; }

    [JsonPropertyName("variacionNeta")]
    public int VariacionNeta { get; set; }

    [JsonPropertyName("inhumadosActuales")]
    public int InhumadosActuales { get; set; }
}

public sealed class DtoEstadisticasInhumacionesEvolucion
{
    [JsonPropertyName("desde")]
    public string Desde { get; set; } = string.Empty;

    [JsonPropertyName("hasta")]
    public string Hasta { get; set; } = string.Empty;

    [JsonPropertyName("observaciones")]
    public List<DtoEstadisticasInhumacionesObservacion> Observaciones { get; set; } = new();
}

public sealed class DtoEstadisticasInhumacionesObservacion
{
    [JsonPropertyName("periodo")]
    public string Periodo { get; set; } = string.Empty;

    [JsonPropertyName("inhumaciones")]
    public int Inhumaciones { get; set; }

    [JsonPropertyName("exhumaciones")]
    public int Exhumaciones { get; set; }
}

// Tipos internos de transporte de los procedimientos Firebird; no se exponen por la API.
public sealed class DtoEstadisticasInhumacionesResumenFila
{
    public int Inhumaciones { get; set; }
    public int Exhumaciones { get; set; }
    public int VariacionNeta { get; set; }
    public int InhumadosActuales { get; set; }
}

public sealed class DtoEstadisticasInhumacionesEvolucionFila
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public int Inhumaciones { get; set; }
    public int Exhumaciones { get; set; }
}
