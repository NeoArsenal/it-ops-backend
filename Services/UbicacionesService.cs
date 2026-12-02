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

    public async Task<List<string>> GetSedesAsync()
    {
        return await _context.Ubicaciones
            .Select(u => u.Sede)
            .Distinct()
            .ToListAsync();
    }

    public async Task<List<string>> GetDepartamentosPorSedeAsync(string sede)
    {
        return await _context.Ubicaciones
            .Where(u => u.Sede.ToLower() == sede.ToLower())
            .Select(u => u.Departamento)
            .Distinct()
            .ToListAsync();
    }

    public async Task<List<string>> GetAreasAsync(string sede, string departamento)
    {
        return await _context.Ubicaciones
            .Where(u => u.Sede.ToLower() == sede.ToLower() && u.Departamento.ToLower() == departamento.ToLower())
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
}

