using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using it_ops_backend.DTOs;
using it_ops_backend.Models;
using it_ops_backend.Services.Interfaces;

namespace it_ops_backend.Controllers;

[ApiController]
[Route("api/ubicaciones")]
[Route("ubicaciones")]
public class UbicacionesController : ControllerBase
{
    private readonly IUbicacionesService _ubicacionesService;

    public UbicacionesController(IUbicacionesService ubicacionesService)
    {
        _ubicacionesService = ubicacionesService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var result = await _ubicacionesService.GetAllAsync();
        return Ok(result);
    }

    [HttpGet("sedes")]
    public async Task<IActionResult> GetSedes([FromQuery] bool soloPublicas = false)
    {
        var sedes = await _ubicacionesService.GetSedesAsync(soloPublicas);
        return Ok(sedes);
    }

    [HttpGet("departamentos")]
    public async Task<IActionResult> GetDepartamentos([FromQuery] string? sede, [FromQuery] bool soloPublicas = false)
    {
        if (string.IsNullOrWhiteSpace(sede)) return Ok(new List<string>());
        var depts = await _ubicacionesService.GetDepartamentosPorSedeAsync(sede, soloPublicas);
        return Ok(depts);
    }

    [HttpGet("sedes/{sede}/departamentos")]
    public async Task<IActionResult> GetDepartamentosRoute(string sede, [FromQuery] bool soloPublicas = false)
    {
        if (string.IsNullOrWhiteSpace(sede)) return Ok(new List<string>());
        var depts = await _ubicacionesService.GetDepartamentosPorSedeAsync(sede, soloPublicas);
        return Ok(depts);
    }

    [HttpGet("areas")]
    public async Task<IActionResult> GetAreas([FromQuery] string? sede, [FromQuery] string? departamento, [FromQuery] bool soloPublicas = false)
    {
        if (string.IsNullOrWhiteSpace(sede) || string.IsNullOrWhiteSpace(departamento)) 
            return Ok(new List<string>());

        var areas = await _ubicacionesService.GetAreasAsync(sede, departamento, soloPublicas);
        return Ok(areas);
    }

    [HttpGet("sedes/{sede}/departamentos/{departamento}/areas")]
    public async Task<IActionResult> GetAreasRoute(string sede, string departamento, [FromQuery] bool soloPublicas = false)
    {
        if (string.IsNullOrWhiteSpace(sede) || string.IsNullOrWhiteSpace(departamento)) 
            return Ok(new List<string>());

        var areas = await _ubicacionesService.GetAreasAsync(sede, departamento, soloPublicas);
        return Ok(areas);
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateUbicacionDto dto)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier)
                     ?? User.FindFirstValue("id")
                     ?? User.FindFirstValue("sub");
        Guid? userId = Guid.TryParse(userIdStr, out var parsedGuid) ? parsedGuid : null;

        var ubicacion = new Ubicacion
        {
            Sede = dto.Sede.Trim(),
            Local = string.IsNullOrWhiteSpace(dto.Local) ? "Principal" : dto.Local.Trim(),
            Departamento = dto.Departamento.Trim(),
            Area = dto.Area.Trim(),
            CodigoEstacion = string.IsNullOrWhiteSpace(dto.CodigoEstacion) ? null : dto.CodigoEstacion.Trim(),
            SoloTI = dto.SoloTI ?? false
        };

        var created = await _ubicacionesService.CreateAsync(ubicacion, userId);
        return Ok(created);
    }

    [Authorize]
    [HttpPatch("renombrar")]
    public async Task<IActionResult> RenameGroup([FromBody] RenameUbicacionGroupDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Nivel) || string.IsNullOrWhiteSpace(dto.SedeActual))
            return BadRequest(new { message = "El nivel y la sede actual son obligatorios." });

        var result = await _ubicacionesService.RenameGroupAsync(dto);
        return Ok(result);
    }

    [Authorize]
    [HttpPatch("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateUbicacionDto dto)
    {
        var updated = await _ubicacionesService.UpdateAsync(id, dto);
        if (updated == null) return NotFound(new { message = "Ubicación no encontrada" });
        return Ok(updated);
    }

    [Authorize]
    [HttpDelete("grupo")]
    public async Task<IActionResult> DeleteGroup([FromQuery] string sede, [FromQuery] string? local = null, [FromQuery] string? departamento = null)
    {
        if (string.IsNullOrWhiteSpace(sede))
            return BadRequest(new { message = "La sede es obligatoria." });

        var count = await _ubicacionesService.DeleteGroupAsync(sede, local, departamento);
        return Ok(new { success = true, deleted = count, message = $"Se eliminaron {count} ubicaciones." });
    }

    [Authorize]
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var deleted = await _ubicacionesService.DeleteAsync(id);
        if (!deleted) return NotFound(new { message = "Ubicación no encontrada" });
        return Ok(new { success = true, message = "Ubicacion eliminada" });
    }
}
