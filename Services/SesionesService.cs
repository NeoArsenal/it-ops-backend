using Microsoft.EntityFrameworkCore;
using it_ops_backend.Data;
using it_ops_backend.DTOs;
using it_ops_backend.Models;
using it_ops_backend.Services.Interfaces;

namespace it_ops_backend.Services;

public class SesionesService : ISesionesService
{
    private readonly ApplicationDbContext _context;
    private readonly CredentialCipherService _cipher;

    public SesionesService(ApplicationDbContext context, CredentialCipherService cipher)
    {
        _context = context;
        _cipher = cipher;
    }

    public async Task<List<EstacionSesion>> GetAllAsync()
    {
        var sesiones = await _context.EstacionSesiones
            .Include(s => s.Activo)
            .OrderByDescending(s => s.ActualizadoEn)
            .ToListAsync();

        foreach (var s in sesiones)
        {
            s.Password = _cipher.Decrypt(s.PasswordCifrada);
        }

        return sesiones;
    }

    public async Task<EstacionSesion?> GetByIdAsync(Guid id)
    {
        var sesion = await _context.EstacionSesiones
            .Include(s => s.Activo)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (sesion != null)
        {
            sesion.Password = _cipher.Decrypt(sesion.PasswordCifrada);
        }

        return sesion;
    }

    public async Task<EstacionSesion> CreateAsync(CreateEstacionSesionDto dto, Guid? registradoPorId)
    {
        var sesion = new EstacionSesion
        {
            UbicacionId = dto.UbicacionId,
            Sede = dto.Sede.Trim(),
            Local = string.IsNullOrWhiteSpace(dto.Local) ? "Principal" : dto.Local.Trim(),
            Departamento = dto.Departamento?.Trim(),
            Estacion = dto.Estacion?.Trim(),
            ActivoId = dto.ActivoId,
            PersonaNombre = dto.PersonaNombre.Trim(),
            UsuarioSistema = dto.UsuarioSistema?.Trim(),
            Correo = dto.Correo?.Trim(),
            PasswordCifrada = _cipher.Encrypt(dto.Password),
            IpAsignada = dto.IpAsignada?.Trim(),
            Anexo = dto.Anexo?.Trim(),
            Observaciones = dto.Observaciones?.Trim(),
            Activa = dto.Activa ?? true,
            RegistradoPorId = registradoPorId,
            CreadoEn = DateTime.UtcNow,
            ActualizadoEn = DateTime.UtcNow
        };

        _context.EstacionSesiones.Add(sesion);
        await _context.SaveChangesAsync();

        sesion.Password = _cipher.Decrypt(sesion.PasswordCifrada);
        return sesion;
    }

    public async Task<EstacionSesion?> UpdateAsync(Guid id, UpdateEstacionSesionDto dto)
    {
        var sesion = await _context.EstacionSesiones.FindAsync(id);
        if (sesion == null) return null;

        if (dto.UbicacionId.HasValue) sesion.UbicacionId = dto.UbicacionId;
        if (!string.IsNullOrWhiteSpace(dto.Sede)) sesion.Sede = dto.Sede.Trim();
        if (dto.Local != null) sesion.Local = string.IsNullOrWhiteSpace(dto.Local) ? "Principal" : dto.Local.Trim();
        if (dto.Departamento != null) sesion.Departamento = dto.Departamento.Trim();
        if (dto.Estacion != null) sesion.Estacion = dto.Estacion.Trim();
        if (dto.ClearActivoId == true) sesion.ActivoId = null;
        else if (dto.ActivoId.HasValue) sesion.ActivoId = dto.ActivoId;
        if (!string.IsNullOrWhiteSpace(dto.PersonaNombre)) sesion.PersonaNombre = dto.PersonaNombre.Trim();
        if (dto.UsuarioSistema != null) sesion.UsuarioSistema = dto.UsuarioSistema.Trim();
        if (dto.Correo != null) sesion.Correo = dto.Correo.Trim();
        if (dto.Password != null)
        {
            sesion.PasswordCifrada = string.IsNullOrEmpty(dto.Password)
                ? null
                : _cipher.Encrypt(dto.Password);
        }
        if (dto.IpAsignada != null) sesion.IpAsignada = dto.IpAsignada.Trim();
        if (dto.Anexo != null) sesion.Anexo = dto.Anexo.Trim();
        if (dto.Observaciones != null) sesion.Observaciones = dto.Observaciones.Trim();
        if (dto.Activa.HasValue) sesion.Activa = dto.Activa.Value;

        sesion.ActualizadoEn = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        sesion.Password = _cipher.Decrypt(sesion.PasswordCifrada);
        return sesion;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var sesion = await _context.EstacionSesiones.FindAsync(id);
        if (sesion == null) return false;
        _context.EstacionSesiones.Remove(sesion);
        await _context.SaveChangesAsync();
        return true;
    }
}
