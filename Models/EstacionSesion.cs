using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace it_ops_backend.Models;

[Table("estacion_sesiones")]
public class EstacionSesion
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Column("ubicacionId")]
    public Guid? UbicacionId { get; set; }

    [Required]
    [Column("sede")]
    public string Sede { get; set; } = string.Empty;

    [Column("local")]
    public string? Local { get; set; }

    [Column("departamento")]
    public string? Departamento { get; set; }

    [Column("estacion")]
    public string? Estacion { get; set; }

    [Column("activoId")]
    public Guid? ActivoId { get; set; }

    [ForeignKey("ActivoId")]
    public Activo? Activo { get; set; }

    [Required]
    [Column("personaNombre")]
    public string PersonaNombre { get; set; } = string.Empty;

    [Column("usuarioSistema")]
    public string? UsuarioSistema { get; set; }

    [Column("correo")]
    public string? Correo { get; set; }

    [JsonIgnore]
    [Column("passwordCifrada")]
    public string? PasswordCifrada { get; set; }

    [NotMapped]
    public string? Password { get; set; }

    [Column("ipAsignada")]
    public string? IpAsignada { get; set; }

    [Column("anexo")]
    public string? Anexo { get; set; }

    [Column("observaciones")]
    public string? Observaciones { get; set; }

    [Column("activa")]
    public bool Activa { get; set; } = true;

    [Column("registradoPorId")]
    public Guid? RegistradoPorId { get; set; }

    [Column("creadoEn")]
    public DateTime CreadoEn { get; set; } = DateTime.UtcNow;

    [Column("actualizadoEn")]
    public DateTime ActualizadoEn { get; set; } = DateTime.UtcNow;
}
