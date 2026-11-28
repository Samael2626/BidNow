using System.Security.Claims;
using System.Threading.RateLimiting;
using BidNow.Controllers;
using BidNow.Data;
using BidNow.Hubs;
using BidNow.Models;
using BidNow.Services;
using BidNow.Workers;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Base de datos
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ??
                       throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

// Identity con roles. Sin confirmacion de correo porque el proyecto no envia emails reales.
builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
        options.User.RequireUniqueEmail = true;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager<BlockedUserSignInManager>();

// Cada minuto se revalida la cookie contra el security stamp del usuario: si un Admin
// lo bloquea, su sesion abierta se cierra como maximo en ese tiempo (por defecto son 30 min)
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.FromMinutes(1);
});

// Un 403 (Forbid) lleva a nuestra pagina amigable en vez de la de Identity
builder.Services.ConfigureApplicationCookie(options =>
{
    options.AccessDeniedPath = "/Home/HttpStatus/403";
});

// Configuracion de negocio y de seed
builder.Services.Configure<AuctionOptions>(builder.Configuration.GetSection(AuctionOptions.SectionName));
builder.Services.Configure<SeedOptions>(builder.Configuration.GetSection(SeedOptions.SectionName));
builder.Services.AddScoped<DbSeeder>();

// Servicios de negocio (inyeccion por interfaz)
builder.Services.AddScoped<IImageService, ImageService>();
builder.Services.AddScoped<IAuctionService, AuctionService>();
builder.Services.AddScoped<ICatalogService, CatalogService>();
builder.Services.AddScoped<IBidService, BidService>();
builder.Services.AddScoped<IRatingService, RatingService>();
builder.Services.AddScoped<IAdminService, AdminService>();

// Tiempo real y cierre automatico
builder.Services.AddSignalR();
builder.Services.AddScoped<IAuctionNotifier, AuctionNotifier>();
builder.Services.AddHostedService<AuctionCloserWorker>();

// Rate limit del endpoint de pujar: ventana fija por usuario (evita spam de pujas)
var auctionOptions = builder.Configuration.GetSection(AuctionOptions.SectionName).Get<AuctionOptions>()
                     ?? new AuctionOptions();
builder.Services.AddRateLimiter(limiter =>
{
    limiter.AddPolicy(BidsController.RateLimitPolicy, http =>
        RateLimitPartition.GetFixedWindowLimiter(
            http.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? http.Connection.RemoteIpAddress?.ToString() ?? "anon",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = auctionOptions.BidRateLimitPermits,
                Window = TimeSpan.FromSeconds(auctionOptions.BidRateLimitWindowSeconds),
                QueueLimit = 0
            }));

    // En vez de una pagina 429 en blanco: JSON si la puja vino por fetch, o redirect al detalle con mensaje
    limiter.OnRejected = async (context, cancellationToken) =>
    {
        const string tooFast = "Estás pujando muy rápido. Espera unos segundos e intenta de nuevo.";
        var http = context.HttpContext;
        if (http.Request.Headers[BidsController.AjaxHeader] == BidsController.AjaxHeaderValue)
        {
            http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            await http.Response.WriteAsJsonAsync(new { success = false, message = tooFast }, cancellationToken);
            return;
        }

        var tempData = http.RequestServices.GetRequiredService<ITempDataDictionaryFactory>().GetTempData(http);
        tempData["Error"] = tooFast;
        tempData.Save();
        // Solo se acepta un id numerico para no construir redirecciones con texto del usuario
        var target = int.TryParse(http.GetRouteValue("id")?.ToString(), out var id)
            ? $"/Auctions/Details/{id}#bid"
            : "/";
        http.Response.Redirect(target);
    };
});

builder.Services.AddControllersWithViews(options =>
{
    // Mensajes de model binding en espanol (ej. cuando llega texto en un campo numerico)
    var messages = options.ModelBindingMessageProvider;
    messages.SetValueMustNotBeNullAccessor(_ => "Este campo es obligatorio.");
    messages.SetMissingBindRequiredValueAccessor(field => $"Falta el valor de {field}.");
    messages.SetAttemptedValueIsInvalidAccessor((value, field) => $"El valor '{value}' no es válido para {field}.");
    messages.SetValueIsInvalidAccessor(value => $"El valor '{value}' no es válido.");
    messages.SetValueMustBeANumberAccessor(field => $"{field} debe ser un número.");
    messages.SetUnknownValueIsInvalidAccessor(field => $"El valor de {field} no es válido.");
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();

    // Aplica migraciones y carga datos demo al arrancar en desarrollo
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Respuestas vacias con codigo de error (ej. NotFound()) se re-ejecutan contra la pagina amigable
app.UseStatusCodePagesWithReExecute("/Home/HttpStatus/{0}");

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// Despues de autenticacion para poder particionar el limite por usuario
app.UseRateLimiter();

app.MapStaticAssets();

// Ruta del area de administracion (/Admin/...) antes de la ruta general
app.MapControllerRoute(
        name: "areas",
        pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages()
    .WithStaticAssets();

app.MapHub<AuctionHub>("/hubs/auction");

app.Run();
