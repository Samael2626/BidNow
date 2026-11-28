using BidNow.Data;
using BidNow.Models;
using BidNow.Services;
using Microsoft.AspNetCore.Identity;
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

app.MapStaticAssets();

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages()
    .WithStaticAssets();

app.Run();
