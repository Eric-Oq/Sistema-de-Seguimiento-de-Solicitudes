using SolicitudesShared;

namespace SolicitudesAPI.Models;

public static class PlazosSolicitudes
{
    public static void Recalcular(Expediente expediente, IReadOnlyCollection<DateTime> inhabiles)
    {
        var limite = expediente.FechaInicio.HasValue
            ? ReglasSolicitud.LimiteRespuesta(expediente.FechaInicio.Value, expediente.TipoSolicitud,
                expediente.Ampliacion, expediente.Prevencion == true ? expediente.FechaContestacionPrevencion : null, inhabiles)
            : null;
        expediente.FechaLimiteRespuesta10dias = expediente.TipoSolicitud == "DAI" ? limite : null;
        expediente.FechaLimiteRespuesta20dias = expediente.TipoSolicitud == "ARCO" ? limite : null;
        if (expediente.FechaPrevencion.HasValue)
            expediente.FechaLimitePrevencion10dias = ReglasSolicitud.SumarDiasHabiles(expediente.FechaPrevencion.Value, 10, inhabiles);
    }
}
