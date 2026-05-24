using GuarderiaWeb.Models.Entities;
using GuarderiaWeb.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace GuarderiaWeb.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Padre> Padres => Set<Padre>();
    public DbSet<Educadora> Educadoras => Set<Educadora>();
    public DbSet<Nino> Ninos => Set<Nino>();
    public DbSet<Grupo> Grupos => Set<Grupo>();
    public DbSet<TandaHorario> Tandas => Set<TandaHorario>();
    public DbSet<InscripcionMensual> Inscripciones => Set<InscripcionMensual>();
    public DbSet<AsistenciaDiaria> Asistencias => Set<AsistenciaDiaria>();
    public DbSet<HoraExtra> HorasExtra => Set<HoraExtra>();
    public DbSet<ActividadDiaria> Actividades => Set<ActividadDiaria>();
    public DbSet<ActividadAlimento> ActividadAlimentos => Set<ActividadAlimento>();
    public DbSet<CategoriaAlimento> CategoriasAlimento => Set<CategoriaAlimento>();
    public DbSet<Alimento> Alimentos => Set<Alimento>();
    public DbSet<TipoComprobanteFiscal> TiposComprobante => Set<TipoComprobanteFiscal>();
    public DbSet<DatosFiscales> DatosFiscales => Set<DatosFiscales>();
    public DbSet<Factura> Facturas => Set<Factura>();
    public DbSet<DetalleFactura> DetallesFactura => Set<DetalleFactura>();
    public DbSet<Pago> Pagos => Set<Pago>();
    public DbSet<PagoComprobante> PagosComprobantes => Set<PagoComprobante>();
    public DbSet<Notificacion> Notificaciones => Set<Notificacion>();
    public DbSet<ConfiguracionSistema> Configuraciones => Set<ConfiguracionSistema>();
    public DbSet<TipoEventoCatalogo> TiposEvento => Set<TipoEventoCatalogo>();
    public DbSet<ConfiguracionNotificacion> ConfiguracionesNotificacion => Set<ConfiguracionNotificacion>();
    public DbSet<PlantillaNotificacion> PlantillasNotificacion => Set<PlantillaNotificacion>();
    public DbSet<RegistroAuditoria> Auditoria => Set<RegistroAuditoria>();
    public DbSet<NotaCredito> NotasCredito => Set<NotaCredito>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Usuario
        builder.Entity<Usuario>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.Email).HasMaxLength(256);
            e.Property(u => u.Nombre).HasMaxLength(100);
            e.Property(u => u.Apellido).HasMaxLength(100);
            e.Property(u => u.PasswordHash).HasMaxLength(512);
            e.Property(u => u.TokenResetPassword).HasMaxLength(64);
            e.Ignore(u => u.NombreCompleto);
        });

        // Padre 1:1 con Usuario
        builder.Entity<Padre>(e =>
        {
            e.HasOne(p => p.Usuario).WithOne(u => u.Padre)
                .HasForeignKey<Padre>(p => p.UsuarioId)
                .OnDelete(DeleteBehavior.Restrict);
            e.Property(p => p.Telefono).HasMaxLength(20);
            e.Property(p => p.TokenVerificacion).HasMaxLength(64);
            e.Ignore(p => p.EstaVerificado);
            e.Ignore(p => p.EmailVerificado);
        });

        // Educadora 1:1 con Usuario
        builder.Entity<Educadora>(e =>
        {
            e.HasOne(ed => ed.Usuario).WithOne(u => u.Educadora)
                .HasForeignKey<Educadora>(ed => ed.UsuarioId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Nino
        builder.Entity<Nino>(e =>
        {
            e.HasOne(n => n.Padre).WithMany(p => p.Ninos)
                .HasForeignKey(n => n.PadreId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(n => n.Grupo).WithMany(g => g.Ninos)
                .HasForeignKey(n => n.GrupoId)
                .OnDelete(DeleteBehavior.SetNull);
            e.Property(n => n.Nombre).HasMaxLength(100);
            e.Property(n => n.Apellido).HasMaxLength(100);
        });

        // Grupo — N:1 con Educadora (varios grupos pueden tener la misma educadora)
        builder.Entity<Grupo>(e =>
        {
            e.HasOne(g => g.Educadora).WithMany(ed => ed.Grupos)
                .HasForeignKey(g => g.EducadoraId)
                .OnDelete(DeleteBehavior.SetNull);
            e.Property(g => g.Nombre).HasMaxLength(100);
        });

        // TandaHorario
        builder.Entity<TandaHorario>(e =>
        {
            e.Property(t => t.CostoMensual).HasColumnType("numeric(10,2)");
            e.Property(t => t.Nombre).HasMaxLength(100);
        });

        // InscripcionMensual - índice único por niño/mes/año
        builder.Entity<InscripcionMensual>(e =>
        {
            e.HasIndex(i => new { i.NinoId, i.Mes, i.Anio }).IsUnique();
            e.HasOne(i => i.Nino).WithMany(n => n.Inscripciones)
                .HasForeignKey(i => i.NinoId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(i => i.Tanda).WithMany(t => t.Inscripciones)
                .HasForeignKey(i => i.TandaId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // AsistenciaDiaria - índice único por niño/fecha
        builder.Entity<AsistenciaDiaria>(e =>
        {
            e.HasIndex(a => new { a.NinoId, a.Fecha }).IsUnique();
            e.HasOne(a => a.Nino).WithMany(n => n.Asistencias)
                .HasForeignKey(a => a.NinoId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(a => a.Tanda).WithMany()
                .HasForeignKey(a => a.TandaId)
                .OnDelete(DeleteBehavior.SetNull);
            e.HasOne(a => a.RegistradaPorEducadora).WithMany(ed => ed.AsistenciasRegistradas)
                .HasForeignKey(a => a.RegistradaPorEducadoraId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // HoraExtra 1:1 con AsistenciaDiaria
        builder.Entity<HoraExtra>(e =>
        {
            e.HasOne(h => h.Asistencia).WithOne(a => a.HoraExtra)
                .HasForeignKey<HoraExtra>(h => h.AsistenciaId)
                .OnDelete(DeleteBehavior.Cascade);
            e.Property(h => h.CostoCalculado).HasColumnType("numeric(10,2)");
        });

        // ActividadDiaria
        builder.Entity<ActividadDiaria>(e =>
        {
            e.HasOne(a => a.Nino).WithMany(n => n.Actividades)
                .HasForeignKey(a => a.NinoId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(a => a.Educadora).WithMany(ed => ed.Actividades)
                .HasForeignKey(a => a.EducadoraId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ActividadAlimento
        builder.Entity<ActividadAlimento>(e =>
        {
            e.HasOne(aa => aa.ActividadDiaria).WithMany(a => a.AlimentosDados)
                .HasForeignKey(aa => aa.ActividadDiariaId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(aa => aa.Alimento).WithMany(al => al.ActividadAlimentos)
                .HasForeignKey(aa => aa.AlimentoId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // CategoriaAlimento / Alimento
        builder.Entity<CategoriaAlimento>(e =>
        {
            e.Property(c => c.Nombre).HasMaxLength(100);
        });
        builder.Entity<Alimento>(e =>
        {
            e.HasOne(a => a.Categoria).WithMany(c => c.Alimentos)
                .HasForeignKey(a => a.CategoriaId)
                .OnDelete(DeleteBehavior.Restrict);
            e.Property(a => a.Nombre).HasMaxLength(200);
        });

        // TipoComprobanteFiscal
        builder.Entity<TipoComprobanteFiscal>(e =>
        {
            e.HasIndex(t => t.Codigo).IsUnique();
            e.Property(t => t.Codigo).HasMaxLength(10);
            e.Property(t => t.Descripcion).HasMaxLength(200);
            e.Ignore(t => t.ProximoNCF);
            e.Ignore(t => t.RangoAgotado);
            e.Ignore(t => t.Vencido);
        });

        // DatosFiscales 1:1 con Padre
        builder.Entity<DatosFiscales>(e =>
        {
            e.HasOne(d => d.Padre).WithOne(p => p.DatosFiscales)
                .HasForeignKey<DatosFiscales>(d => d.PadreId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(d => d.TipoComprobantePorDefecto).WithMany(t => t.DatosFiscalesDefault)
                .HasForeignKey(d => d.TipoComprobantePorDefectoId)
                .OnDelete(DeleteBehavior.SetNull);
            e.Property(d => d.RncCedula).HasMaxLength(20);
            e.Property(d => d.RazonSocial).HasMaxLength(200);
        });

        // Factura
        builder.Entity<Factura>(e =>
        {
            e.HasIndex(f => f.NumeroComprobante).IsUnique();
            e.HasIndex(f => f.NumeroFactura).IsUnique();
            e.Property(f => f.NumeroFactura).HasMaxLength(20);
            e.HasOne(f => f.Padre).WithMany(p => p.Facturas)
                .HasForeignKey(f => f.PadreId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(f => f.Nino).WithMany(n => n.Facturas)
                .HasForeignKey(f => f.NinoId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(f => f.TipoComprobanteFiscal).WithMany(t => t.Facturas)
                .HasForeignKey(f => f.TipoComprobanteFiscalId)
                .OnDelete(DeleteBehavior.Restrict);
            e.Property(f => f.Subtotal).HasColumnType("numeric(12,2)");
            e.Property(f => f.Itbis).HasColumnType("numeric(12,2)");
            e.Property(f => f.Total).HasColumnType("numeric(12,2)");
            e.Property(f => f.NumeroComprobante).HasMaxLength(30);
        });

        // DetalleFactura
        builder.Entity<DetalleFactura>(e =>
        {
            e.HasOne(d => d.Factura).WithMany(f => f.Detalles)
                .HasForeignKey(d => d.FacturaId)
                .OnDelete(DeleteBehavior.Cascade);
            e.Property(d => d.PrecioUnitario).HasColumnType("numeric(12,2)");
            e.Property(d => d.Subtotal).HasColumnType("numeric(12,2)");
            e.Property(d => d.Cantidad).HasColumnType("numeric(10,2)");
        });

        // Pago
        builder.Entity<Pago>(e =>
        {
            e.HasIndex(p => p.NumeroPago).IsUnique();
            e.Property(p => p.NumeroPago).HasMaxLength(20);
            e.Property(p => p.NumeroFacturaOriginal).HasMaxLength(20);
            e.HasOne(p => p.Factura).WithMany(f => f.Pagos)
                .HasForeignKey(p => p.FacturaId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(p => p.ValidadoPorAdmin).WithMany()
                .HasForeignKey(p => p.ValidadoPorAdminId)
                .OnDelete(DeleteBehavior.SetNull);
            e.Property(p => p.Monto).HasColumnType("numeric(12,2)");
            // TieneComprobante es una propiedad calculada en memoria, no se mapea a columna
            e.Ignore(p => p.TieneComprobante);
        });

        // PagoComprobante — tabla separada 1:1 con Pago, solo se carga bajo demanda
        builder.Entity<PagoComprobante>(e =>
        {
            e.HasOne(c => c.Pago).WithOne(p => p.Comprobante)
                .HasForeignKey<PagoComprobante>(c => c.PagoId)
                .OnDelete(DeleteBehavior.Cascade); // si se borra el pago, se borra el comprobante
        });

        // Notificacion
        builder.Entity<Notificacion>(e =>
        {
            e.HasOne(n => n.UsuarioDestino).WithMany(u => u.Notificaciones)
                .HasForeignKey(n => n.UsuarioDestinoId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ConfiguracionSistema - clave única
        builder.Entity<ConfiguracionSistema>(e =>
        {
            e.HasIndex(c => c.Clave).IsUnique();
            e.Property(c => c.Clave).HasMaxLength(100);
            e.Property(c => c.Grupo).HasMaxLength(50);
        });

        // TipoEventoCatalogo — Id fijo, coincide con los valores del enum TipoEvento
        builder.Entity<TipoEventoCatalogo>(e =>
        {
            e.ToTable("TiposEvento");
            e.Property(t => t.Nombre).HasMaxLength(100);
            e.Property(t => t.Descripcion).HasMaxLength(300);
        });

        // ConfiguracionNotificacion - único por tipo de evento, FK a TiposEvento
        builder.Entity<ConfiguracionNotificacion>(e =>
        {
            e.HasIndex(c => c.TipoEvento).IsUnique();
            e.HasOne(c => c.TipoEventoCatalogo).WithMany()
                .HasForeignKey(c => c.TipoEvento)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // PlantillaNotificacion - único por configuración + canal, FK a TiposEvento
        builder.Entity<PlantillaNotificacion>(e =>
        {
            e.HasIndex(p => new { p.ConfiguracionNotificacionId, p.Canal }).IsUnique();
            e.HasOne(p => p.ConfiguracionNotificacion).WithMany(c => c.Plantillas)
                .HasForeignKey(p => p.ConfiguracionNotificacionId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(p => p.TipoEventoCatalogo).WithMany()
                .HasForeignKey(p => p.TipoEvento)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // NotaCredito — N:1 con Factura, N:1 con Usuario (admin que la generó)
        builder.Entity<NotaCredito>(e =>
        {
            e.HasIndex(nc => nc.NumeroNotaCredito).IsUnique();
            e.Property(nc => nc.NumeroNotaCredito).HasMaxLength(20);
            e.Property(nc => nc.NumeroFacturaOriginal).HasMaxLength(20);
            e.HasOne(nc => nc.Factura).WithMany(f => f.NotasCredito)
                .HasForeignKey(nc => nc.FacturaId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(nc => nc.GeneradaPorAdmin).WithMany()
                .HasForeignKey(nc => nc.GeneradaPorAdminId)
                .OnDelete(DeleteBehavior.Restrict);
            e.Property(nc => nc.NumeroComprobante).HasMaxLength(30);
            e.Property(nc => nc.NCFOriginal).HasMaxLength(30);
            e.Property(nc => nc.Motivo).HasMaxLength(500);
            e.Property(nc => nc.Monto).HasColumnType("numeric(12,2)");
            e.HasIndex(nc => nc.NumeroComprobante).IsUnique();
            // Campos DGII — opcionales hasta que se implemente el envío del e-CF
            e.Property(nc => nc.CodigoSeguridad).IsRequired(false);
            e.Property(nc => nc.KeyXml).IsRequired(false);
            e.Property(nc => nc.RespuestaDGII).IsRequired(false);
        });

        // RegistroAuditoria - solo insert, FK opcional a Usuario
        builder.Entity<RegistroAuditoria>(e =>
        {
            e.HasOne(r => r.Usuario).WithMany()
                .HasForeignKey(r => r.UsuarioId)
                .OnDelete(DeleteBehavior.SetNull);
            e.Property(r => r.Accion).HasMaxLength(50);
            e.Property(r => r.Entidad).HasMaxLength(100);
            e.Property(r => r.UsuarioNombre).HasMaxLength(200);
            e.Property(r => r.Descripcion).HasMaxLength(1000);
            e.HasIndex(r => r.Fecha);
            e.HasIndex(r => new { r.Entidad, r.EntidadId });
        });
    }
}
