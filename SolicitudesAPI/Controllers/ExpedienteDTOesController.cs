using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using SolicitudesAPI.Models;
using SolicitudesShared;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SolicitudesAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class ExpedientesController : ControllerBase
    {
        private readonly SistemaSolicitudesContext _context;
        private readonly ILogger<ExpedientesController> _logger;

        public ExpedientesController(SistemaSolicitudesContext context, ILogger<ExpedientesController> logger)
        {
            _context = context;
            _logger = logger;
        }

        [HttpGet("Lista")]
        public async Task<ActionResult> Lista()
        {
            var responseApi = new ResponseAPI<List<ExpedienteDTO>>();
            var listaExpedienteDTO = new List<ExpedienteDTO>();

            try
            {
                foreach (var expediente in await _context.Expedientes.Include(e => e.SesionesComite).ToListAsync())
                {
                    listaExpedienteDTO.Add(new ExpedienteDTO
                    {
                        Id = expediente.Id,
                        Version = expediente.Version,
                        Folio = expediente.Folio,
                        // Dentro del foreach de Lista
                        AnoAdmision = expediente.AnoAdmision ?? 0,
                        NombreSolicitante = expediente.NombreSolicitante,
                        FechaInicio = expediente.FechaInicio ?? default(DateTime),
                        Estado = expediente.Estado,
                        ContenidoSolicitud = expediente.ContenidoSolicitud,
                        MesAdmision = expediente.MesAdmision,
                        TipoSolicitud = expediente.TipoSolicitud,
                        TipoDerecho = expediente.TipoDerecho,
                        FechaLimiteRespuesta10dias = expediente.FechaLimiteRespuesta10dias,
                        Ampliacion = expediente.Ampliacion,
                        NumeroSesionComiteAmpliacion = expediente.NumeroSesionComiteAmpliacion ?? 0,
                        FechaSesionComiteAmpliacion = expediente.FechaSesionComiteAmpliacion,
                        FechaLimiteRespuesta20dias = expediente.FechaLimiteRespuesta20dias,
                        FechaRespuesta = expediente.FechaRespuesta,
                        PromedioDiasRespuesta = expediente.PromedioDiasRespuesta ?? 0,
                        Prevencion = expediente.Prevencion ?? false,
                        FechaPrevencion = expediente.FechaPrevencion,
                        FechaContestacionPrevencion = expediente.FechaContestacionPrevencion,
                        SubsanaPrevencionReinicoTramite = expediente.SubsanaPrevencionReinicoTramite,
                        FechaLimitePrevencion10dias = expediente.FechaLimitePrevencion10dias,
                        RecibidaRegistrada = expediente.RecibidaRegistrada,
                        MedioRecepcionSolicitudManual = expediente.MedioRecepcionSolicitudManual,
                        ComoDeseaRecibirRespuestaPersonaSolicitante = expediente.ComoDeseaRecibirRespuestaPersonaSolicitante,
                        CorreoElectronicoSolicitante = expediente.CorreoElectronicoSolicitante,
                        AreaPoseedoraInformacion = expediente.AreaPoseedoraInformacion,
                        Materia = expediente.Materia,
                        PartidoJudicial = expediente.PartidoJudicial,
                        CiudadSolicitante = expediente.CiudadSolicitante,
                        Tematica = expediente.Tematica,
                        TematicaEspecifica = expediente.TematicaEspecifica,
                        SentidoRespuesta = expediente.SentidoRespuesta,
                        PrecisionSentidoRespuesta = expediente.PrecisionSentidoRespuesta,
                        ModalidadEntrega = expediente.ModalidadEntrega,
                        Cobro = expediente.Cobro,
                        RecursoRevision = expediente.RecursoRevision,
                        NumeroRecursoRevision = expediente.NumeroRecursoRevision ?? 0,
                        DatosRecursoRevision = expediente.DatosRecursoRevision,
                        Nota = expediente.Nota,
                        SesionesComite = expediente.SesionesComite.Select(s => new SesionComiteDTO
                        {
                            Id = s.Id, NumeroSesion = s.NumeroSesion, FechaSesion = s.FechaSesion,
                            MotivoTipoActa = s.MotivoTipoActa
                        }).ToList(),
                        
                    });
                }
                responseApi.Exito = true;
                responseApi.Data = listaExpedienteDTO;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "No fue posible consultar las solicitudes.");
                responseApi.Exito = false;
                responseApi.Mensaje = "No fue posible consultar las solicitudes.";
                return StatusCode(500, responseApi);
            }
            return Ok(responseApi);
        }

        [HttpPost("Crear")]
        [Authorize(Roles = "ADMINISTRADOR,SUPERVISIÓN,CAPTURA")]
        public async Task<ActionResult> Crear(ExpedienteDTO expediente)
        {
            var responseApi = new ResponseAPI<int>();
            try
            {
                if (string.IsNullOrWhiteSpace(expediente.Estado)) expediente.Estado = "PROCESO";
                if (string.IsNullOrWhiteSpace(expediente.Cobro)) expediente.Cobro = "NO";
                var errores = ReglasSolicitud.Validar(expediente, false);
                if (errores.Count > 0)
                {
                    responseApi.Exito = false;
                    responseApi.Mensaje = "Complete o corrija los siguientes campos: " + string.Join(", ", errores);
                    return BadRequest(responseApi);
                }

                var folioNormalizado = expediente.Folio!.Trim();
                bool existeFolio = await _context.Expedientes.AnyAsync(e => e.Folio != null && e.Folio.Trim() == folioNormalizado);
                if (existeFolio)
                {
                    responseApi.Exito = false;
                    responseApi.Mensaje = $"El folio '{folioNormalizado}' ya se encuentra registrado.";
                    return Conflict(responseApi);
                }

                // 🔥 AQUÍ ESTABA EL ERROR: Ahora mapeamos TODOS los campos al crear 🔥
                var dbExpediente = new Expediente
                {
                    Folio = folioNormalizado,
                    AnoAdmision = expediente.AnoAdmision == 0 ? null : expediente.AnoAdmision,
                    NombreSolicitante = expediente.NombreSolicitante,
                    FechaInicio = expediente.FechaInicio,
                    Estado = expediente.Estado,
                    ContenidoSolicitud = expediente.ContenidoSolicitud,
                    MesAdmision = expediente.MesAdmision,
                    TipoSolicitud = expediente.TipoSolicitud,
                    TipoDerecho = expediente.TipoDerecho,
                    FechaLimiteRespuesta10dias = expediente.FechaLimiteRespuesta10dias,
                    Ampliacion = expediente.Ampliacion,
                    NumeroSesionComiteAmpliacion = expediente.NumeroSesionComiteAmpliacion,
                    FechaSesionComiteAmpliacion = expediente.FechaSesionComiteAmpliacion,
                    FechaLimiteRespuesta20dias = expediente.FechaLimiteRespuesta20dias,
                    FechaRespuesta = expediente.FechaRespuesta,
                    PromedioDiasRespuesta = expediente.PromedioDiasRespuesta,
                    Prevencion = expediente.Prevencion,
                    FechaPrevencion = expediente.FechaPrevencion,
                    FechaContestacionPrevencion = expediente.FechaContestacionPrevencion,
                    SubsanaPrevencionReinicoTramite = expediente.SubsanaPrevencionReinicoTramite,
                    FechaLimitePrevencion10dias = expediente.FechaLimitePrevencion10dias,
                    RecibidaRegistrada = expediente.RecibidaRegistrada,
                    MedioRecepcionSolicitudManual = expediente.MedioRecepcionSolicitudManual,
                    ComoDeseaRecibirRespuestaPersonaSolicitante = expediente.ComoDeseaRecibirRespuestaPersonaSolicitante,
                    CorreoElectronicoSolicitante = expediente.CorreoElectronicoSolicitante,
                    AreaPoseedoraInformacion = expediente.AreaPoseedoraInformacion,
                    Materia = expediente.Materia,
                    PartidoJudicial = expediente.PartidoJudicial,
                    CiudadSolicitante = expediente.CiudadSolicitante,
                    Tematica = expediente.Tematica,
                    TematicaEspecifica = expediente.TematicaEspecifica,
                    SentidoRespuesta = expediente.SentidoRespuesta,
                    PrecisionSentidoRespuesta = expediente.PrecisionSentidoRespuesta,
                    ModalidadEntrega = expediente.ModalidadEntrega,
                    Cobro = expediente.Cobro,
                    RecursoRevision = expediente.RecursoRevision,
                    NumeroRecursoRevision = expediente.NumeroRecursoRevision,
                    DatosRecursoRevision = expediente.DatosRecursoRevision,
                    Nota = expediente.Nota,
                    SesionesComite = expediente.SesionesComite.Select(s => new SesionComiteExpediente
                    {
                        NumeroSesion = s.NumeroSesion, FechaSesion = s.FechaSesion, MotivoTipoActa = s.MotivoTipoActa
                    }).ToList()
                };

                var inhabiles = await _context.DiaInhabilManual.Select(d => d.Fecha).ToListAsync();
                PlazosSolicitudes.Recalcular(dbExpediente, inhabiles);
                _context.Expedientes.Add(dbExpediente);
                if (await _context.SaveChangesAsync() <= 0)
                    return StatusCode(500, new ResponseAPI<int> { Exito = false, Mensaje = "No se guardó la solicitud." });

                responseApi.Exito = true;
                responseApi.Data = dbExpediente.Id;
            }
            catch (DbUpdateException ex) when (EsFolioDuplicado(ex))
            {
                return Conflict(new ResponseAPI<int> { Exito = false, Mensaje = "El folio ya se encuentra registrado." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "No fue posible crear la solicitud.");
                responseApi.Exito = false;
                responseApi.Mensaje = "No fue posible guardar la solicitud.";
                return StatusCode(500, responseApi);
            }
            return Ok(responseApi);
        }

        [HttpPut("Actualizar/{id}")]
        [Authorize(Roles = "ADMINISTRADOR,SUPERVISIÓN,CAPTURA")]
        public async Task<IActionResult> Actualizar(int id, [FromBody] ExpedienteDTO expediente)
        {
            if (id != expediente.Id)
                return BadRequest(new ResponseAPI<int> { Exito = false, Mensaje = "El ID del expediente no coincide." });

            var expedienteExistente = await _context.Expedientes.Include(e => e.SesionesComite)
                .SingleOrDefaultAsync(e => e.Id == id);
            if (expedienteExistente == null)
                return NotFound(new ResponseAPI<int> { Exito = false, Mensaje = "Expediente no encontrado." });

            if (expediente.Version == null || expediente.Version.Length != 8)
                return BadRequest(new ResponseAPI<int> { Exito = false, Mensaje = "Falta la versión del expediente. Vuelva a abrirlo antes de guardar." });

            bool cambiaATerminada = ReglasSolicitud.Normalizar(expediente.Estado) == "TERMINADA"
                && ReglasSolicitud.Normalizar(expedienteExistente.Estado) != "TERMINADA";
            var errores = ReglasSolicitud.Validar(expediente, true, cambiaATerminada);
            if (errores.Count > 0)
                return BadRequest(new ResponseAPI<int> { Exito = false, Mensaje = "Complete o corrija los siguientes campos: " + string.Join(", ", errores) });

            var folioNormalizado = expediente.Folio!.Trim();
            bool folioDuplicado = await _context.Expedientes.AnyAsync(e => e.Id != id && e.Folio != null && e.Folio.Trim() == folioNormalizado);
            if (folioDuplicado)
                return Conflict(new ResponseAPI<int> { Exito = false, Mensaje = $"El folio '{folioNormalizado}' ya se encuentra registrado en otro expediente." });

            // 🔥 Actualización de campos (Incluyendo el Folio que antes no se guardaba)
            expedienteExistente.Folio = folioNormalizado;
            expedienteExistente.AnoAdmision = expediente.AnoAdmision == 0 ? null : expediente.AnoAdmision;
            expedienteExistente.NombreSolicitante = expediente.NombreSolicitante;
            expedienteExistente.MesAdmision = expediente.MesAdmision;
            expedienteExistente.TipoSolicitud = expediente.TipoSolicitud;
            expedienteExistente.TipoDerecho = expediente.TipoDerecho;
            expedienteExistente.FechaInicio = expediente.FechaInicio;
            expedienteExistente.FechaLimiteRespuesta10dias = expediente.FechaLimiteRespuesta10dias;
            expedienteExistente.Ampliacion = expediente.Ampliacion;
            expedienteExistente.NumeroSesionComiteAmpliacion = expediente.NumeroSesionComiteAmpliacion;
            expedienteExistente.FechaSesionComiteAmpliacion = expediente.FechaSesionComiteAmpliacion;
            expedienteExistente.FechaLimiteRespuesta20dias = expediente.FechaLimiteRespuesta20dias;
            expedienteExistente.Estado = expediente.Estado;
            expedienteExistente.FechaRespuesta = expediente.FechaRespuesta;
            expedienteExistente.PromedioDiasRespuesta = expediente.PromedioDiasRespuesta;
            expedienteExistente.Prevencion = expediente.Prevencion;
            expedienteExistente.FechaPrevencion = expediente.FechaPrevencion;
            expedienteExistente.FechaContestacionPrevencion = expediente.FechaContestacionPrevencion;
            expedienteExistente.SubsanaPrevencionReinicoTramite = expediente.SubsanaPrevencionReinicoTramite;
            expedienteExistente.FechaLimitePrevencion10dias = expediente.FechaLimitePrevencion10dias;
            expedienteExistente.RecibidaRegistrada = expediente.RecibidaRegistrada;
            expedienteExistente.MedioRecepcionSolicitudManual = expediente.MedioRecepcionSolicitudManual;
            expedienteExistente.ComoDeseaRecibirRespuestaPersonaSolicitante = expediente.ComoDeseaRecibirRespuestaPersonaSolicitante;
            expedienteExistente.CorreoElectronicoSolicitante = expediente.CorreoElectronicoSolicitante;
            expedienteExistente.ContenidoSolicitud = expediente.ContenidoSolicitud;
            expedienteExistente.AreaPoseedoraInformacion = expediente.AreaPoseedoraInformacion;
            expedienteExistente.Materia = expediente.Materia;
            expedienteExistente.PartidoJudicial = expediente.PartidoJudicial;
            expedienteExistente.CiudadSolicitante = expediente.CiudadSolicitante;
            expedienteExistente.Tematica = expediente.Tematica;
            expedienteExistente.TematicaEspecifica = expediente.TematicaEspecifica;
            expedienteExistente.SentidoRespuesta = expediente.SentidoRespuesta;
            expedienteExistente.PrecisionSentidoRespuesta = expediente.PrecisionSentidoRespuesta;
            expedienteExistente.ModalidadEntrega = expediente.ModalidadEntrega;
            expedienteExistente.Cobro = expediente.Cobro;
            expedienteExistente.RecursoRevision = expediente.RecursoRevision;
            expedienteExistente.NumeroRecursoRevision = expediente.NumeroRecursoRevision;
            expedienteExistente.DatosRecursoRevision = expediente.DatosRecursoRevision;
            expedienteExistente.Nota = expediente.Nota;

            try
            {
                var idsExistentes = expedienteExistente.SesionesComite.Select(s => s.Id).ToHashSet();
                if (expediente.SesionesComite.Any(s => s.Id != 0 && !idsExistentes.Contains(s.Id))
                    || expediente.SesionesComite.Where(s => s.Id != 0).GroupBy(s => s.Id).Any(g => g.Count() > 1))
                    return BadRequest(new ResponseAPI<int> { Exito = false, Mensaje = "Las sesiones del Comité no corresponden al expediente." });
                foreach (var sesion in expedienteExistente.SesionesComite.ToList())
                {
                    var actual = expediente.SesionesComite.FirstOrDefault(s => s.Id == sesion.Id);
                    if (actual == null) _context.SesionesComiteExpediente.Remove(sesion);
                    else
                    {
                        sesion.NumeroSesion = actual.NumeroSesion;
                        sesion.FechaSesion = actual.FechaSesion;
                        sesion.MotivoTipoActa = actual.MotivoTipoActa;
                    }
                }
                foreach (var sesion in expediente.SesionesComite.Where(s => s.Id == 0))
                    expedienteExistente.SesionesComite.Add(new SesionComiteExpediente
                    {
                        NumeroSesion = sesion.NumeroSesion, FechaSesion = sesion.FechaSesion,
                        MotivoTipoActa = sesion.MotivoTipoActa
                    });
                var inhabiles = await _context.DiaInhabilManual.Select(d => d.Fecha).ToListAsync();
                PlazosSolicitudes.Recalcular(expedienteExistente, inhabiles);
                _context.Entry(expedienteExistente).Property(e => e.Version).OriginalValue = expediente.Version;
                _context.Entry(expedienteExistente).Property(e => e.Estado).IsModified = true;
                if (await _context.SaveChangesAsync() <= 0)
                    return Conflict(new ResponseAPI<int> { Exito = false, Mensaje = "No se detectaron cambios para guardar." });
                return Ok(new ResponseAPI<int> { Exito = true, Data = expedienteExistente.Id });
            }
            catch (DbUpdateConcurrencyException)
            {
                return Conflict(new ResponseAPI<int> { Exito = false, Mensaje = "El expediente cambió desde que lo abrió. Recárguelo antes de guardar." });
            }
            catch (DbUpdateException ex) when (EsFolioDuplicado(ex))
            {
                return Conflict(new ResponseAPI<int> { Exito = false, Mensaje = "El folio ya se encuentra registrado." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "No fue posible actualizar la solicitud {Id}.", id);
                return StatusCode(500, new ResponseAPI<int> { Exito = false, Mensaje = "No fue posible actualizar la solicitud." });
            }
        }

        private static bool EsFolioDuplicado(DbUpdateException exception) =>
            exception.InnerException is SqlException sql && sql.Number is 2601 or 2627;

        [HttpDelete("Eliminar/{id}")]
        [Authorize(Roles = "ADMINISTRADOR")]
        public async Task<IActionResult> Eliminar(int id)
        {
            var responseApi = new ResponseAPI<int>();
            try
            {
                var dbExpediente = await _context.Expedientes.FirstOrDefaultAsync(e => e.Id == id);
                if (dbExpediente != null)
                {
                    _context.Expedientes.Remove(dbExpediente);
                    await _context.SaveChangesAsync();
                    responseApi.Exito = true;
                }
                else
                {
                    responseApi.Exito = false;
                    responseApi.Mensaje = "No encontrado";
                }
            }
            catch (Exception ex)
            {
                responseApi.Exito = false;
                responseApi.Mensaje = ex.Message;
            }
            return Ok(responseApi);
        }

        [HttpGet("BuscarPorTexto")]
        public async Task<ActionResult> BuscarPorTexto([FromQuery] string filtro)
        {
            var responseApi = new ResponseAPI<List<ExpedienteDTO>>();
            var listaExpedienteDTO = new List<ExpedienteDTO>();

            try
            {
                var query = _context.Expedientes.AsQueryable();
                if (!string.IsNullOrWhiteSpace(filtro))
                {
                    filtro = filtro.ToLower();
                    query = query.Where(e =>
                        (e.Folio != null && e.Folio.ToLower().Contains(filtro)) ||
                        (e.NombreSolicitante != null && e.NombreSolicitante.ToLower().Contains(filtro)) ||
                        (e.Estado != null && e.Estado.ToLower().Contains(filtro)) ||
                        (e.ContenidoSolicitud != null && e.ContenidoSolicitud.ToLower().Contains(filtro))
                    );
                }

                var expedientes = await query.ToListAsync();
                foreach (var expediente in expedientes)
                {
                    listaExpedienteDTO.Add(new ExpedienteDTO
                    {
                        Id = expediente.Id,
                        Folio = expediente.Folio,
                        NombreSolicitante = expediente.NombreSolicitante,
                        FechaInicio = expediente.FechaInicio ?? default(DateTime),
                        Estado = expediente.Estado,
                        ContenidoSolicitud = expediente.ContenidoSolicitud
                    });
                }
                responseApi.Exito = true;
                responseApi.Data = listaExpedienteDTO;
            }
            catch (Exception ex)
            {
                responseApi.Exito = false;
                responseApi.Mensaje = ex.Message;
            }
            return Ok(responseApi);
        }
    }
}