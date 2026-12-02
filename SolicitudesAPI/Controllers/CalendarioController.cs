using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Sistema_de_Seguimiento_de_Solicitudes.Models;
using SolicitudesAPI.Models;
using SolicitudesShared;
using System.Collections.Generic;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class CalendarioController : ControllerBase
{
    private readonly SistemaSolicitudesContext _context;

    public CalendarioController(SistemaSolicitudesContext context)
    {
        _context = context;
    }

    [HttpGet("Obtener_dias")]
    public async Task<ActionResult<List<CalendarioDTO>>> Obtener()
    {
        var dias = await _context.Calendario.
            Select(d => new CalendarioDTO
            {
                Fecha = d.Fecha,
                Activo = d.Activo
            }).ToListAsync();


        return Ok(dias);
    }

    [HttpPost("Guardar_dia")]
    [Authorize(Roles = "ADMINISTRADOR")]
    public async Task<ActionResult> Guardar(List<CalendarioDTO> diasActivos)
    {
        var responseApi = new ResponseAPI<List<CalendarioDTO>>();

        if(diasActivos == null || diasActivos.Count == 0)
        {
            responseApi.Exito = false;
            responseApi.Mensaje = "No se recibieron días activos.";
            return BadRequest(responseApi);
        }

        // Guardar los días activos en la base de datos
        foreach (var dia in diasActivos)
        {
            // Verificar si el día ya existe en la base de datos

            bool existe = await _context.Calendario
                .AnyAsync(d => d.Fecha == dia.Fecha);

            if (!existe)
            {
                var nuevoDia = new Calendario
                {
                    Fecha = dia.Fecha,
                    Activo = dia.Activo
                };

                _context.Calendario.Add(nuevoDia);
            }
        }

        await _context.SaveChangesAsync();

        //DiasActivos = diasActivos;

        return Ok(new { mensaje = "Dias guardados correctamente"});
    }

    [HttpGet ("Get_DiasInhabiles")]
    public async Task<ActionResult<List<DiaInhabilManualDTO>>> ObtenerDiasInhabiles()
    {
        var dias = await _context.DiaInhabilManual
            .Select(d => new DiaInhabilManualDTO
            {
                Fecha = d.Fecha.Date
            })
            .ToListAsync();

        return Ok(dias);
    }

    // guardar dia uno por uno
    [HttpPost ("Guardar_DiasInhabiles")]
    [Authorize(Roles = "ADMINISTRADOR")]
    public async Task<IActionResult> Guardar_DiaInhabil([FromBody] DiaInhabilManualDTO diaInhabil)
    {
        //fecha = fecha.Date;

        if (diaInhabil == null || diaInhabil == default)
        {
            return BadRequest("La fecha es requerida.");
        }

        var fecha = diaInhabil.Fecha.Date;

        await using var transaction = await _context.Database.BeginTransactionAsync();
        if (!await _context.DiaInhabilManual.AnyAsync(d => d.Fecha == fecha))
        {
            _context.DiaInhabilManual.Add(new DiaInhabilManual { Fecha = fecha });
            await _context.SaveChangesAsync();

            await RecalcularFechasLimiteEnSolicitudes();
        }

        await transaction.CommitAsync();
        return Ok(new { mensaje = "Día inhábil guardado correctamente." });
    }
        
    [HttpDelete("Eliminar_DiaInhabil/{fecha}")]
    [Authorize(Roles = "ADMINISTRADOR")]
    public async Task<IActionResult> Eliminar_DiaInhabil(DateTime fecha)
    {
        var fechaNormalizada = fecha.Date;

        await using var transaction = await _context.Database.BeginTransactionAsync();
        var diaInhabil = await _context.DiaInhabilManual
            .FirstOrDefaultAsync(d => d.Fecha == fechaNormalizada);

        if (diaInhabil == null)
        {
            return NotFound();
        }

        _context.DiaInhabilManual.Remove(diaInhabil);
        await _context.SaveChangesAsync();

        await RecalcularFechasLimiteEnSolicitudes();

        await transaction.CommitAsync();
        return NoContent();
    }

    private async Task RecalcularFechasLimiteEnSolicitudes()
    {
        var diasInhabiles = await _context.DiaInhabilManual
            .Select(d => d.Fecha.Date)
            .ToListAsync();

        var expedientes = await _context.Expedientes
            .Where(e => e.FechaInicio != null && (e.Estado == null ||
                (e.Estado.ToUpper() != "TERMINADA" && e.Estado.ToUpper() != "DESECHADA" && e.Estado.ToUpper() != "CANCELADA")))
            .ToListAsync();

        foreach (var expediente in expedientes)
            PlazosSolicitudes.Recalcular(expediente, diasInhabiles);

        await _context.SaveChangesAsync();
    }
}
