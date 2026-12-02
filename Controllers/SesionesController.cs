using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using it_ops_backend.DTOs;
using it_ops_backend.Services.Interfaces;

namespace it_ops_backend.Controllers;

[ApiController]
[Route("api/sesiones")]
[Authorize]
[EnableRateLimiting("GeneralApiPolicy")]
public class SesionesController : ControllerBase
{
    private readonly ISesionesService _sesionesService;

    public SesionesController(ISesionesService sesionesService)
    {
        _sesionesService = sesionesService;
    }

    private Guid? GetCurrentUserId()
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier)
                     ?? User.FindFirstValue("id")
                     ?? User.FindFirstValue("sub");
        return Guid.TryParse(userIdStr, out var parsed) ? parsed : null;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var sesiones = await _sesionesService.GetAllAsync();
        return Ok(sesiones);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var sesion = await _sesionesService.GetByIdAsync(id);
        if (sesion == null) return NotFound(new { message = "Sesión no encontrada." });
        return Ok(sesion);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateEstacionSesionDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Sede) || string.IsNullOrWhiteSpace(dto.PersonaNombre))
        {
            return BadRequest(new { message = "La sede y el nombre de la persona son obligatorios." });
        }

        var created = await _sesionesService.CreateAsync(dto, GetCurrentUserId());
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPatch("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateEstacionSesionDto dto)
    {
        var updated = await _sesionesService.UpdateAsync(id, dto);
        if (updated == null) return NotFound(new { message = "Sesión no encontrada." });
        return Ok(updated);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var deleted = await _sesionesService.DeleteAsync(id);
        if (!deleted) return NotFound(new { message = "Sesión no encontrada." });
        return Ok(new { success = true, message = "Sesión eliminada correctamente." });
    }
}
