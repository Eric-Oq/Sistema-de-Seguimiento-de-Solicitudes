namespace SolicitudesAPI.Models;

public class SesionComiteExpediente
{
    public int Id { get; set; }
    public int ExpedienteId { get; set; }
    public int? NumeroSesion { get; set; }
    public DateTime? FechaSesion { get; set; }
    public string? MotivoTipoActa { get; set; }
    public Expediente Expediente { get; set; } = null!;
}
