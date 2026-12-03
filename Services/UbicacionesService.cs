using Microsoft.EntityFrameworkCore;
using it_ops_backend.Data;
using it_ops_backend.DTOs;
using it_ops_backend.Models;
using it_ops_backend.Services.Interfaces;

namespace it_ops_backend.Services;

public class UbicacionesService : IUbicacionesService
{
    private readonly ApplicationDbContext _context;

    public UbicacionesService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<Ubicacion>> GetAllAsync()
    {
        return await _context.Ubicaciones
            .Include(u => u.CreadoPor)
            .OrderByDescending(u => u.CreadoEn)
            .ToListAsync();
    }

    public async Task<List<string>> GetSedesAsync(bool soloPublicas = false)
    {
        var query = _context.Ubicaciones.AsQueryable();
        if (soloPublicas) query = query.Where(u => !u.SoloTI);
        return await query
            .Select(u => u.Sede)
            .Distinct()
            .ToListAsync();
    }

    public async Task<List<string>> GetDepartamentosPorSedeAsync(string sede, bool soloPublicas = false)
    {
        var query = _context.Ubicaciones
            .Where(u => u.Sede.ToLower() == sede.ToLower());
        if (soloPublicas) query = query.Where(u => !u.SoloTI);
        return await query
            .Select(u => u.Departamento)
            .Distinct()
            .ToListAsync();
    }

    public async Task<List<string>> GetAreasAsync(string sede, string departamento, bool soloPublicas = false)
    {
        var query = _context.Ubicaciones
            .Where(u => u.Sede.ToLower() == sede.ToLower() && u.Departamento.ToLower() == departamento.ToLower());
        if (soloPublicas) query = query.Where(u => !u.SoloTI);
        return await query
            .Select(u => u.Area)
            .Distinct()
            .ToListAsync();
    }

    public async Task<Ubicacion> CreateAsync(Ubicacion ubicacion, Guid? usuarioId)
    {
        ubicacion.CreadoPorId = usuarioId;
        if (string.IsNullOrWhiteSpace(ubicacion.Local))
            ubicacion.Local = "Principal";
        _context.Ubicaciones.Add(ubicacion);
        await _context.SaveChangesAsync();
        return ubicacion;
    }

    public async Task<Ubicacion?> UpdateAsync(Guid id, UpdateUbicacionDto dto)
    {
        var ubi = await _context.Ubicaciones.FindAsync(id);
        if (ubi == null) return null;

        if (!string.IsNullOrWhiteSpace(dto.Sede)) ubi.Sede = dto.Sede.Trim();
        if (dto.Local != null) ubi.Local = string.IsNullOrWhiteSpace(dto.Local) ? "Principal" : dto.Local.Trim();
        if (!string.IsNullOrWhiteSpace(dto.Departamento)) ubi.Departamento = dto.Departamento.Trim();
        if (!string.IsNullOrWhiteSpace(dto.Area)) ubi.Area = dto.Area.Trim();
        if (dto.CodigoEstacion != null) ubi.CodigoEstacion = dto.CodigoEstacion.Trim();
        if (dto.SoloTI.HasValue) ubi.SoloTI = dto.SoloTI.Value;
        ubi.ActualizadoEn = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        return ubi;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var ubi = await _context.Ubicaciones.FindAsync(id);
        if (ubi == null) return false;
        _context.Ubicaciones.Remove(ubi);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<int> DeleteGroupAsync(string sede, string? local = null, string? departamento = null)
    {
        var s = sede.Trim().ToLower();
        var query = _context.Ubicaciones.Where(u => u.Sede.ToLower() == s);

        if (!string.IsNullOrWhiteSpace(local))
        {
            var l = local.Trim().ToLower();
            query = query.Where(u => ((u.Local ?? "Principal").ToLower()) == l);
        }

        if (!string.IsNullOrWhiteSpace(departamento))
        {
            var d = departamento.Trim().ToLower();
            query = query.Where(u => u.Departamento.ToLower() == d);
        }

        var items = await query.ToListAsync();
        if (items.Count == 0) return 0;

        var ids = items.Select(x => x.Id).ToList();

        // Limpiar referencias FK antes de eliminar
        var activosRef = await _context.Activos.Where(a => a.UbicacionId.HasValue && ids.Contains(a.UbicacionId.Value)).ToListAsync();
        foreach (var a in activosRef) a.UbicacionId = null;

        var ipsRef = await _context.DireccionesIP.Where(ip => ip.UbicacionId.HasValue && ids.Contains(ip.UbicacionId.Value)).ToListAsync();
        foreach (var ip in ipsRef) ip.UbicacionId = null;

        _context.Ubicaciones.RemoveRange(items);
        await _context.SaveChangesAsync();
        return items.Count;
    }

    public async Task<object> RenameGroupAsync(RenameUbicacionGroupDto dto)
    {
        var nivel = (dto.Nivel ?? "").Trim().ToUpperInvariant();
        var sedeOld = (dto.SedeActual ?? "").Trim().ToLower();
        var localOld = string.IsNullOrWhiteSpace(dto.LocalActual) ? null : dto.LocalActual.Trim().ToLower();
        var deptoOld = string.IsNullOrWhiteSpace(dto.DepartamentoActual) ? null : dto.DepartamentoActual.Trim().ToLower();
        var estOld = string.IsNullOrWhiteSpace(dto.EstacionActual) ? null : dto.EstacionActual.Trim().ToLower();

        static bool MatchLocal(string? dbLocal, string? targetLower)
        {
            if (targetLower == null) return true;
            var norm = string.IsNullOrWhiteSpace(dbLocal) ? "principal" : dbLocal.Trim().ToLower();
            return norm == targetLower;
        }

        static bool MatchText(string? dbVal, string? targetLower)
        {
            if (targetLower == null) return true;
            return (dbVal ?? "").Trim().ToLower() == targetLower;
        }

        // 1. Actualizar Ubicaciones
        var allUbis = await _context.Ubicaciones
            .Where(u => u.Sede.ToLower() == sedeOld)
            .ToListAsync();

        var matchedUbis = allUbis.Where(u =>
            (nivel == "SEDE") ||
            (nivel == "LOCAL" && MatchLocal(u.Local, localOld)) ||
            (nivel == "DEPARTAMENTO" && MatchLocal(u.Local, localOld) && MatchText(u.Departamento, deptoOld)) ||
            (nivel == "ESTACION" && MatchLocal(u.Local, localOld) && MatchText(u.Departamento, deptoOld) && MatchText(u.Area, estOld))
        ).ToList();

        foreach (var u in matchedUbis)
        {
            if (!string.IsNullOrWhiteSpace(dto.NuevaSede)) u.Sede = dto.NuevaSede.Trim();
            if (!string.IsNullOrWhiteSpace(dto.NuevoLocal)) u.Local = dto.NuevoLocal.Trim();
            if (!string.IsNullOrWhiteSpace(dto.NuevoDepartamento)) u.Departamento = dto.NuevoDepartamento.Trim();
            if (!string.IsNullOrWhiteSpace(dto.NuevaEstacion)) u.Area = dto.NuevaEstacion.Trim();
            if (dto.NuevoCodigoEstacion != null && nivel == "ESTACION")
                u.CodigoEstacion = string.IsNullOrWhiteSpace(dto.NuevoCodigoEstacion) ? null : dto.NuevoCodigoEstacion.Trim();
            if (dto.NuevoSoloTI.HasValue && nivel == "ESTACION")
                u.SoloTI = dto.NuevoSoloTI.Value;
            u.ActualizadoEn = DateTime.UtcNow;
        }

        // 2. Actualizar Activos de Inventario en cascada
        var allActivos = await _context.Activos
            .Where(a => a.Sede != null && a.Sede.ToLower() == sedeOld)
            .ToListAsync();

        var matchedActivos = allActivos.Where(a =>
        {
            var estActivo = string.IsNullOrWhiteSpace(a.UbicacionTexto) ? a.Departamento : a.UbicacionTexto;
            return (nivel == "SEDE") ||
                   (nivel == "LOCAL" && MatchLocal(a.Local, localOld)) ||
                   (nivel == "DEPARTAMENTO" && MatchLocal(a.Local, localOld) && MatchText(a.Departamento, deptoOld)) ||
                   (nivel == "ESTACION" && MatchLocal(a.Local, localOld) && MatchText(a.Departamento, deptoOld) && MatchText(estActivo, estOld));
        }).ToList();

        foreach (var a in matchedActivos)
        {
            if (!string.IsNullOrWhiteSpace(dto.NuevaSede)) a.Sede = dto.NuevaSede.Trim();
            if (!string.IsNullOrWhiteSpace(dto.NuevoLocal)) a.Local = dto.NuevoLocal.Trim();
            if (!string.IsNullOrWhiteSpace(dto.NuevoDepartamento)) a.Departamento = dto.NuevoDepartamento.Trim();
            if (!string.IsNullOrWhiteSpace(dto.NuevaEstacion)) a.UbicacionTexto = dto.NuevaEstacion.Trim();
            a.FechaActualizacion = DateTime.UtcNow;
        }

        // 3. Actualizar Sesiones de Estación en cascada
        var allSesiones = await _context.EstacionSesiones
            .Where(s => s.Sede.ToLower() == sedeOld)
            .ToListAsync();

        var matchedSesiones = allSesiones.Where(s =>
            (nivel == "SEDE") ||
            (nivel == "LOCAL" && MatchLocal(s.Local, localOld)) ||
            (nivel == "DEPARTAMENTO" && MatchLocal(s.Local, localOld) && MatchText(s.Departamento, deptoOld)) ||
            (nivel == "ESTACION" && MatchLocal(s.Local, localOld) && MatchText(s.Departamento, deptoOld) && MatchText(s.Estacion, estOld))
        ).ToList();

        foreach (var s in matchedSesiones)
        {
            if (!string.IsNullOrWhiteSpace(dto.NuevaSede)) s.Sede = dto.NuevaSede.Trim();
            if (!string.IsNullOrWhiteSpace(dto.NuevoLocal)) s.Local = dto.NuevoLocal.Trim();
            if (!string.IsNullOrWhiteSpace(dto.NuevoDepartamento)) s.Departamento = dto.NuevoDepartamento.Trim();
            if (!string.IsNullOrWhiteSpace(dto.NuevaEstacion)) s.Estacion = dto.NuevaEstacion.Trim();
            s.ActualizadoEn = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync();

        return new
        {
            success = true,
            ubicacionesActualizadas = matchedUbis.Count,
            activosActualizados = matchedActivos.Count,
            sesionesActualizadas = matchedSesiones.Count
        };
    }
}

