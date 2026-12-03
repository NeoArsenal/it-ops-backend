using System.Text;
using Microsoft.EntityFrameworkCore;
using it_ops_backend.Data;
using it_ops_backend.Models;
using it_ops_backend.Services.Interfaces;

namespace it_ops_backend.Services;

public class ActivosService : IActivosService
{
    private readonly ApplicationDbContext _context;

    public ActivosService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<Activo>> GetAllAsync()
    {
        return await _context.Activos
            .Include(a => a.Intervenciones)
                .ThenInclude(i => i.Tecnico)
            .Include(a => a.UbicacionRelacion)
            .AsSplitQuery()
            .OrderByDescending(a => a.FechaRegistro)
            .ToListAsync();
    }

    public async Task<Activo?> GetByIdAsync(Guid id)
    {
        return await _context.Activos
            .Include(a => a.Intervenciones)
                .ThenInclude(i => i.Tecnico)
            .Include(a => a.UbicacionRelacion)
            .AsSplitQuery()
            .FirstOrDefaultAsync(a => a.Id == id);
    }

    public async Task<Activo?> GetByCodigoAsync(string codigo)
    {
        return await _context.Activos
            .Include(a => a.Intervenciones)
                .ThenInclude(i => i.Tecnico)
            .AsSplitQuery()
            .FirstOrDefaultAsync(a => a.Codigo.ToLower() == codigo.Trim().ToLower());
    }

    public async Task<Activo> CreateAsync(Activo activo, Guid? tecnicoId = null)
    {
        if (!activo.UbicacionId.HasValue && !string.IsNullOrWhiteSpace(activo.Sede))
        {
            var sedeNorm = activo.Sede.Trim().ToLower();
            var deptoNorm = (activo.Departamento ?? "General").Trim().ToLower();
            var matchUbi = await _context.Ubicaciones
                .FirstOrDefaultAsync(u => u.Sede.ToLower() == sedeNorm && u.Departamento.ToLower() == deptoNorm);
            if (matchUbi != null)
            {
                activo.UbicacionId = matchUbi.Id;
            }
        }
        else if (activo.UbicacionId.HasValue)
        {
            var ubi = await _context.Ubicaciones.FindAsync(activo.UbicacionId.Value);
            if (ubi != null)
            {
                activo.Sede = ubi.Sede;
                activo.Local = ubi.Local;
                activo.Departamento = ubi.Departamento;
                if (string.IsNullOrWhiteSpace(activo.UbicacionTexto))
                    activo.UbicacionTexto = ubi.Area;
            }
        }

        _context.Activos.Add(activo);

        // Hito inicial de trazabilidad: alta del equipo
        var detalle = new StringBuilder($"[ALTA] Equipo {activo.Codigo} registrado en inventario");
        var desc = $"{activo.Tipo} {activo.Marca} {activo.Modelo}".Trim();
        if (!string.IsNullOrWhiteSpace(desc)) detalle.Append($" ({desc})");
        detalle.Append('.');
        detalle.Append($"\nEstado inicial: {activo.Estado}");
        var ubicacionInicial = FormatUbicacion(activo.Sede, activo.Local, activo.Departamento, activo.UbicacionTexto);
        detalle.Append($"\nUbicación: {ubicacionInicial}");
        if (!string.IsNullOrWhiteSpace(activo.IpPrincipal)) detalle.Append($"\nIP Principal: {activo.IpPrincipal}");
        if (!string.IsNullOrWhiteSpace(activo.Responsable)) detalle.Append($"\nResponsable: {activo.Responsable}");
        if (activo.FechaIngreso.HasValue) detalle.Append($"\nFecha de ingreso: {activo.FechaIngreso.Value:dd/MM/yyyy}");

        _context.Intervenciones.Add(new Intervencion
        {
            ActivoId = activo.Id,
            Descripcion = detalle.ToString(),
            TecnicoId = tecnicoId ?? activo.RegistradoPorId,
            Fecha = DateTime.UtcNow
        });

        await _context.SaveChangesAsync();
        return activo;
    }

    /// <summary>
    /// Aplica cambios parciales y registra automáticamente un hito de trazabilidad
    /// con el detalle (antes → después) de cada campo modificado.
    /// </summary>
    public async Task<Activo?> UpdateAsync(Guid id, Action<Activo> applyChanges, Guid? tecnicoId = null, DateTime? fechaIntervencion = null)
    {
        var activo = await _context.Activos.FindAsync(id);
        if (activo == null) return null;

        var antes = Snapshot.From(activo);
        applyChanges(activo);
        var despues = Snapshot.From(activo);

        var descripcion = BuildAuditDescription(antes, despues);
        if (descripcion != null)
        {
            // Validar que el técnico exista para no violar la FK en PostgreSQL
            if (tecnicoId.HasValue)
            {
                var existeTecnico = await _context.Usuarios.AnyAsync(u => u.Id == tecnicoId.Value);
                if (!existeTecnico)
                {
                    tecnicoId = null;
                }
            }

            var fechaFinal = fechaIntervencion.HasValue
                ? (fechaIntervencion.Value.Kind == DateTimeKind.Utc
                    ? fechaIntervencion.Value
                    : DateTime.SpecifyKind(fechaIntervencion.Value, DateTimeKind.Utc))
                : DateTime.UtcNow;

            activo.FechaActualizacion = DateTime.UtcNow;
            _context.Intervenciones.Add(new Intervencion
            {
                ActivoId = activo.Id,
                Descripcion = descripcion,
                TecnicoId = tecnicoId,
                Fecha = fechaFinal
            });
            await _context.SaveChangesAsync();
        }

        return activo;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var activo = await _context.Activos.FindAsync(id);
        if (activo == null) return false;

        _context.Activos.Remove(activo);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<Intervencion> AddIntervencionAsync(Guid activoId, string descripcion, Guid? tecnicoId, DateTime? fecha = null)
    {
        var intervencion = new Intervencion
        {
            ActivoId = activoId,
            Descripcion = descripcion,
            TecnicoId = tecnicoId,
            Fecha = fecha ?? DateTime.UtcNow
        };

        _context.Intervenciones.Add(intervencion);
        await _context.SaveChangesAsync();
        return intervencion;
    }

    // ------------------------------------------------------------------
    // Helpers de auditoría
    // ------------------------------------------------------------------

    private record Snapshot(
        string Codigo, string Tipo, string Estado, string? Marca, string? Modelo,
        string? NumeroSerie, string? CodigoFactura, string? Sede, string? Local, string? Departamento,
        string? Ubicacion, string? IpPrincipal, string? IpSecundaria, string? MacAddress,
        string? Responsable, string? Observaciones, DateTime? FechaIngreso, DateTime? FechaBaja)
    {
        public static Snapshot From(Activo a) => new(
            a.Codigo, a.Tipo, a.Estado, a.Marca, a.Modelo, a.NumeroSerie, a.CodigoFactura,
            a.Sede, a.Local, a.Departamento, a.UbicacionTexto, a.IpPrincipal, a.IpSecundaria, a.MacAddress,
            a.Responsable, a.Observaciones, a.FechaIngreso, a.FechaBaja);
    }

    private static bool Changed(string? a, string? b) =>
        !string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);

    private static string Show(string? v) => string.IsNullOrWhiteSpace(v) ? "—" : v.Trim();

    private static string FormatUbicacion(string? sede, string? local, string? depto, string? ubic)
    {
        var parts = new[] { sede, local, depto, ubic }.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim());
        var s = string.Join(" / ", parts);
        return string.IsNullOrWhiteSpace(s) ? "Almacén TI" : s;
    }

    private static string? BuildAuditDescription(Snapshot a, Snapshot d)
    {
        var estadoCambio = Changed(a.Estado, d.Estado);
        var ubicCambio = Changed(a.Sede, d.Sede) || Changed(a.Local, d.Local) || Changed(a.Departamento, d.Departamento) || Changed(a.Ubicacion, d.Ubicacion);
        var respCambio = Changed(a.Responsable, d.Responsable);
        var obsCambio = Changed(a.Observaciones, d.Observaciones);

        var datosCambio = new List<string>();
        if (Changed(a.Codigo, d.Codigo)) datosCambio.Add($"Código: {Show(a.Codigo)} → {Show(d.Codigo)}");
        if (Changed(a.Tipo, d.Tipo)) datosCambio.Add($"Tipo: {Show(a.Tipo)} → {Show(d.Tipo)}");
        if (Changed(a.Marca, d.Marca)) datosCambio.Add($"Marca: {Show(a.Marca)} → {Show(d.Marca)}");
        if (Changed(a.Modelo, d.Modelo)) datosCambio.Add($"Modelo: {Show(a.Modelo)} → {Show(d.Modelo)}");
        if (Changed(a.NumeroSerie, d.NumeroSerie)) datosCambio.Add($"S/N: {Show(a.NumeroSerie)} → {Show(d.NumeroSerie)}");
        if (Changed(a.CodigoFactura, d.CodigoFactura)) datosCambio.Add($"Factura: {Show(a.CodigoFactura)} → {Show(d.CodigoFactura)}");
        if (Changed(a.IpPrincipal, d.IpPrincipal)) datosCambio.Add($"IP Principal: {Show(a.IpPrincipal)} → {Show(d.IpPrincipal)}");
        if (Changed(a.IpSecundaria, d.IpSecundaria)) datosCambio.Add($"IP Secundaria: {Show(a.IpSecundaria)} → {Show(d.IpSecundaria)}");
        if (Changed(a.MacAddress, d.MacAddress)) datosCambio.Add($"MAC: {Show(a.MacAddress)} → {Show(d.MacAddress)}");
        if (a.FechaIngreso?.Date != d.FechaIngreso?.Date)
            datosCambio.Add($"Fecha ingreso: {(a.FechaIngreso.HasValue ? a.FechaIngreso.Value.ToString("dd/MM/yyyy") : "—")} → {(d.FechaIngreso.HasValue ? d.FechaIngreso.Value.ToString("dd/MM/yyyy") : "—")}");
        if (a.FechaBaja?.Date != d.FechaBaja?.Date)
            datosCambio.Add($"Fecha baja: {(a.FechaBaja.HasValue ? a.FechaBaja.Value.ToString("dd/MM/yyyy") : "—")} → {(d.FechaBaja.HasValue ? d.FechaBaja.Value.ToString("dd/MM/yyyy") : "—")}");

        if (!estadoCambio && !ubicCambio && !respCambio && !obsCambio && datosCambio.Count == 0)
            return null; // Sin cambios reales: no se ensucia el historial

        var nuevoEstado = (d.Estado ?? "").ToUpperInvariant();
        string tag;
        string titulo;

        if (estadoCambio && nuevoEstado == "REPARACION")
        {
            tag = "[SISTEMAS]"; titulo = "Equipo ingresado al Área de Sistemas para revisión técnica";
        }
        else if (estadoCambio && nuevoEstado == "TALLER_EXTERNO")
        {
            tag = "[TALLER EXTERNO]"; titulo = "Equipo derivado a taller externo / proveedor especializado";
        }
        else if (estadoCambio && (nuevoEstado == "OPERATIVO" || nuevoEstado == "DISPONIBLE") &&
                 (string.Equals(a.Estado, "REPARACION", StringComparison.OrdinalIgnoreCase) ||
                  string.Equals(a.Estado, "TALLER_EXTERNO", StringComparison.OrdinalIgnoreCase)))
        {
            tag = "[REPARADO]"; titulo = nuevoEstado == "OPERATIVO"
                ? "Equipo reparado y devuelto a operación"
                : "Equipo reparado y guardado en Almacén TI";
        }
        else if (estadoCambio && nuevoEstado == "BAJA")
        {
            tag = "[BAJA]"; titulo = "Equipo declarado en baja / chatarra";
        }
        else if (estadoCambio && nuevoEstado == "RESCATADO")
        {
            tag = "[RESCATE]"; titulo = "Piezas rescatadas para repuestos";
        }
        else if (ubicCambio || respCambio)
        {
            var estabaAsignado = !string.IsNullOrWhiteSpace(a.Sede) || !string.IsNullOrWhiteSpace(a.Responsable);
            tag = estabaAsignado ? "[TRASLADO]" : "[ASIGNACION]";
            titulo = estabaAsignado ? "Equipo reasignado / trasladado" : "Equipo asignado a área";
        }
        else if (estadoCambio)
        {
            tag = "[ESTADO]"; titulo = $"Cambio de estado a {d.Estado}";
        }
        else
        {
            tag = "[EDICION]"; titulo = "Datos del equipo actualizados";
        }

        var sb = new StringBuilder($"{tag} {titulo}.");
        if (estadoCambio) sb.Append($"\nEstado: {Show(a.Estado)} → {Show(d.Estado)}");
        if (ubicCambio)
            sb.Append($"\nUbicación: {FormatUbicacion(a.Sede, a.Local, a.Departamento, a.Ubicacion)} → {FormatUbicacion(d.Sede, d.Local, d.Departamento, d.Ubicacion)}");
        if (respCambio) sb.Append($"\nResponsable: {Show(a.Responsable)} → {Show(d.Responsable)}");
        foreach (var linea in datosCambio) sb.Append($"\n{linea}");
        if (obsCambio && !string.IsNullOrWhiteSpace(d.Observaciones)) sb.Append($"\nObservación: {d.Observaciones!.Trim()}");

        return sb.ToString();
    }
}
