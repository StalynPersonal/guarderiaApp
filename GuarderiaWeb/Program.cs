using GuarderiaWeb.Components.Hubs;
using GuarderiaWeb.Data;
using GuarderiaWeb.Extensions;
using GuarderiaWeb.Helpers;
using GuarderiaWeb.Services;
using GuarderiaWeb.Services.Notificaciones;
using Microsoft.EntityFrameworkCore;
using MudBlazor.Services;

// Modo de compatibilidad de timestamps para Npgsql:
// Trata DateTime como 'timestamp without time zone' en lugar de requerir DateTimeKind.Utc.
// Permite usar DateTime.Today y DateTime.Now sin que Npgsql lance excepción.
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var builder = WebApplication.CreateBuilder(args);

// ── Blazor Server + MudBlazor ──────────────────────────────────────────────────
builder.Services.AddRazorPages();
builder.Services.AddServerSideBlazor();

// MudBlazor — registra todos los servicios necesarios (MudDialog, MudSnackbar, etc.)
builder.Services.AddMudServices(config =>
{
    // Configuración global del Snackbar (notificaciones toast)
    config.SnackbarConfiguration.PositionClass = MudBlazor.Defaults.Classes.Position.BottomRight;
    config.SnackbarConfiguration.PreventDuplicates = true;
    config.SnackbarConfiguration.VisibleStateDuration = 4000;
});

// ── Controllers (para /api/auth, /api/files) ───────────────────────────────────
builder.Services.AddControllers();

// ── HttpContextAccessor (necesario para leer la cookie del JWT en Blazor) ─────
builder.Services.AddHttpContextAccessor();

// ── Base de datos — EF Core con PostgreSQL (Npgsql) ───────────────────────────
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default"),
        pg => pg.EnableRetryOnFailure(3)));

// Factory para servicios que necesitan su propio DbContext aislado
// (evita "second operation" cuando NavMenu y la página usan Db en paralelo)
builder.Services.AddDbContextFactory<ApplicationDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default"),
        pg => pg.EnableRetryOnFailure(3)),
    ServiceLifetime.Scoped);


// ── Autenticación custom JWT + cookies HttpOnly ────────────────────────────────
builder.Services.AddAuthPersonalizada(builder.Configuration);

// ── Servicios de negocio (Scoped: uno por circuito Blazor) ────────────────────
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddScoped<IAuditoriaService, AuditoriaService>();
builder.Services.AddScoped<IConfiguracionService, ConfiguracionService>();
builder.Services.AddScoped<INinoService, NinoService>();
builder.Services.AddScoped<IHorarioService, HorarioService>();
builder.Services.AddScoped<IComprobanteFiscalService, ComprobanteFiscalService>();
builder.Services.AddScoped<IFacturacionService, FacturacionService>();
builder.Services.AddScoped<IPagoService, PagoService>();
builder.Services.AddScoped<INotaCreditoService, NotaCreditoService>();
builder.Services.AddScoped<IDgiiService, DgiiService>();
builder.Services.AddHttpClient("DGII");          // Cliente HTTP nombrado para el API de la DGII
builder.Services.AddHttpClient("MetaWhatsApp");  // Cliente HTTP para la Meta WhatsApp Cloud API


// ── Sistema de notificaciones multi-canal ─────────────────────────────────────
builder.Services.AddScoped<DashboardChannel>();
builder.Services.AddScoped<EmailChannel>();
builder.Services.AddScoped<WhatsAppChannel>();
builder.Services.AddScoped<INotificacionDispatcher, NotificacionDispatcher>();

// ── Helpers de generación de documentos (XML fiscal — pendiente de implementar) ──
builder.Services.AddScoped<IGeneradorXML, GeneradorXML>();

// ── Logging ────────────────────────────────────────────────────────────────────
builder.Logging.AddConsole();

var app = builder.Build();

// ── Middleware pipeline ────────────────────────────────────────────────────────

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();   // HTTPS Strict Transport Security en producción
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

// Autenticación y autorización van después de UseRouting
app.UseAuthentication();
app.UseAuthorization();

// ── Endpoints ─────────────────────────────────────────────────────────────────
app.MapBlazorHub();
app.MapFallbackToPage("/_Host");

// API Controllers (/api/auth, /api/files)
app.MapControllers();

// Hub de SignalR para notificaciones en tiempo real
app.MapHub<NotificacionHub>("/hubs/notificaciones");

app.Run();
