using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;

namespace SolicitudesShared;

public static class ReglasSolicitud
{
    public static readonly string[] PartidosJudiciales =
    [
        "MEXICALI", "TIJUANA", "ENSENADA", "TECATE", "PLAYAS DE ROSARITO",
        "SAN QUINTÍN", "SAN FELIPE", "ESTATAL / GENERAL"
    ];

    public static DateTime SumarDiasHabiles(DateTime inicio, int dias, IEnumerable<DateTime> inhabiles)
    {
        var fechas = inhabiles.Select(x => x.Date).ToHashSet();
        var fecha = inicio.Date;
        while (dias > 0)
        {
            fecha = fecha.AddDays(1);
            if (fecha.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday && !fechas.Contains(fecha))
                dias--;
        }
        return fecha;
    }

    public static int DiasHabilesRestantes(DateTime hoy, DateTime limite, IEnumerable<DateTime> inhabiles)
    {
        var fechas = inhabiles.Select(x => x.Date).ToHashSet();
        var desde = hoy.Date;
        var hasta = limite.Date;
        int signo = hasta >= desde ? 1 : -1;
        int dias = 0;
        while (desde != hasta)
        {
            desde = desde.AddDays(signo);
            if (desde.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday && !fechas.Contains(desde))
                dias += signo;
        }
        return dias == 0 && hasta < hoy.Date ? -1 : dias;
    }

    public static DateTime? LimiteRespuesta(DateTime inicio, string? tipo, string? ampliacion,
        DateTime? contestacionPrevencion, IEnumerable<DateTime> inhabiles)
    {
        if (inicio == default || (tipo != "DAI" && tipo != "ARCO"))
            return null;
        if (contestacionPrevencion.HasValue)
            return SumarDiasHabiles(contestacionPrevencion.Value, 20, inhabiles);
        int dias = tipo == "DAI" ? 10 : 20;
        if (Normalizar(ampliacion) == "SI") dias += 10;
        return SumarDiasHabiles(inicio, dias, inhabiles);
    }

    public static bool RequiereComite(ExpedienteDTO expediente)
    {
        var sentido = Normalizar(expediente.SentidoRespuesta);
        var precision = Normalizar(expediente.PrecisionSentidoRespuesta);
        var clasificacion = Normalizar(expediente.Tematica);
        var tematica = Normalizar(expediente.TematicaEspecifica);
        var modalidad = Normalizar(expediente.ModalidadEntrega);
        return Normalizar(expediente.Ampliacion) == "SI"
            || EsSupuestoComite(sentido) || EsSupuestoComite(precision) || EsSupuestoComite(clasificacion) || EsSupuestoComite(tematica)
            || tematica.Contains("VERSIONES PUBLICAS") || modalidad.Contains("VERSIONES PUBLICAS")
            || (Normalizar(expediente.TipoSolicitud) == "ARCO" && sentido == "IMPROCEDENCIA");
    }

    private static bool EsSupuestoComite(string valor) =>
        valor is "INEXISTENCIA" or "RESERVADA" or "CONFIDENCIAL" or "INCOMPETENCIA"
            or "TOTAL INCOMPETENCIA" or "PARCIAL INCOMPETENCIA";

    public static List<string> Validar(ExpedienteDTO expediente, bool editar, bool validarTerminacion = true)
    {
        var errores = new List<string>();
        if (editar && expediente.Id <= 0) errores.Add("Identificador del expediente");
        if (string.IsNullOrWhiteSpace(expediente.Folio)) errores.Add("Folio");
        if (string.IsNullOrWhiteSpace(expediente.NombreSolicitante)) errores.Add("Nombre del solicitante");
        if (expediente.TipoSolicitud is not ("DAI" or "ARCO")) errores.Add("Tipo de solicitud (DAI o ARCO)");
        if (expediente.FechaInicio == default) errores.Add("Fecha de inicio del trámite");
        if (Normalizar(expediente.ComoDeseaRecibirRespuestaPersonaSolicitante) == "CORREO ELECTRONICO"
            && string.IsNullOrWhiteSpace(expediente.CorreoElectronicoSolicitante))
            errores.Add("Correo electrónico del solicitante");
        if (!string.IsNullOrWhiteSpace(expediente.CorreoElectronicoSolicitante)
            && !new EmailAddressAttribute().IsValid(expediente.CorreoElectronicoSolicitante.Trim()))
            errores.Add("Correo electrónico válido");
        if (!string.IsNullOrWhiteSpace(expediente.PartidoJudicial)
            && !PartidosJudiciales.Contains(expediente.PartidoJudicial))
            errores.Add("Partido judicial válido");
        if (editar && validarTerminacion && Normalizar(expediente.Estado) == "TERMINADA")
        {
            if (string.IsNullOrWhiteSpace(expediente.SentidoRespuesta)) errores.Add("Sentido de respuesta");
            if (!expediente.FechaRespuesta.HasValue) errores.Add("Fecha de respuesta");
        }
        bool requiereComite = RequiereComite(expediente);
        if (requiereComite && expediente.SesionesComite.Count == 0)
            errores.Add("Al menos una sesión del Comité");
        if (requiereComite && expediente.SesionesComite.Any(x => !x.NumeroSesion.HasValue || x.NumeroSesion <= 0 || !x.FechaSesion.HasValue))
            errores.Add("Número y fecha de cada sesión del Comité");
        return errores;
    }

    public static string Normalizar(string? texto)
    {
        var descompuesto = (texto ?? string.Empty).Trim().ToUpperInvariant().Normalize(NormalizationForm.FormD);
        return new string(descompuesto.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray())
            .Normalize(NormalizationForm.FormC);
    }
}
