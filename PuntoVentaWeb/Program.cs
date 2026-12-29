using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using PuntoVentaWeb.Data;
using PuntoVentaWeb.Services;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(opciones =>
{
    opciones.ListenAnyIP(5000);
});
// Add services to the container.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/login";
        options.LogoutPath = "/auth/logout";
        options.AccessDeniedPath = "/login";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromHours(12);
        options.SlidingExpiration = true;
    });
builder.Services.AddAuthorization();

builder.Services.AddRazorPages();
builder.Services.AddServerSideBlazor();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<PuntoVentaWeb.Services.CotizacionService>();
builder.Services.AddScoped<PuntoVentaWeb.Services.VentaService>();
builder.Services.AddScoped<PuntoVentaWeb.Services.ImpresionPosService>();
builder.Services.AddScoped<PuntoVentaWeb.Services.EmailService>();
builder.Services.AddScoped<PuntoVentaWeb.Services.ClienteService>();
builder.Services.AddScoped<PuntoVentaWeb.Services.ConfiguracionService>();
builder.Services.AddScoped<PuntoVentaWeb.Services.ProduccionService>();
builder.Services.AddScoped<AgendaService>();
builder.Services.AddScoped<ReporteVentasService>();
builder.Services.AddScoped<ReporteVentasExportService>();
builder.Services.AddBootstrapBlazor();
builder.Services.AddHttpClient<WhatsAppService>();
builder.Services.AddSingleton<WeatherForecastService>();
builder.Services.AddScoped(sp => new HttpClient());
var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

// COMENTADO:
// app.UseHttpsRedirection(); 

app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

static string SanitizarReturnUrl(string? returnUrl)
{
    if (string.IsNullOrWhiteSpace(returnUrl) || !returnUrl.StartsWith("/") || returnUrl.StartsWith("//"))
        return "/";
    return returnUrl;
}

// SSO desde WinForms (token de un solo uso con expiración de 60 segundos)
app.MapGet("/sso", async (HttpContext ctx, AuthService auth, string? token, string? returnUrl) =>
{
    string destino = SanitizarReturnUrl(returnUrl);
    if (string.IsNullOrWhiteSpace(token))
        return Results.Redirect($"/login?returnUrl={Uri.EscapeDataString(destino)}");

    var user = await auth.ConsumirTokenSsoAsync(token);
    if (user == null)
        return Results.Redirect($"/login?error=1&returnUrl={Uri.EscapeDataString(destino)}");

    var principal = AuthService.CrearPrincipal(user, CookieAuthenticationDefaults.AuthenticationScheme);
    await ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
    return Results.Redirect(destino);
}).AllowAnonymous();

// Login clásico por formulario (dispositivos en red local)
app.MapPost("/auth/login", async (HttpContext ctx, AuthService auth) =>
{
    var form = await ctx.Request.ReadFormAsync();
    string usuario = form["usuario"].ToString();
    string password = form["password"].ToString();
    string destino = SanitizarReturnUrl(form["returnUrl"].ToString());

    var user = await auth.ValidarCredencialesAsync(usuario, password);
    if (user == null)
        return Results.Redirect($"/login?error=1&returnUrl={Uri.EscapeDataString(destino)}");

    var principal = AuthService.CrearPrincipal(user, CookieAuthenticationDefaults.AuthenticationScheme);
    await ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
    return Results.Redirect(destino);
}).AllowAnonymous();

app.MapGet("/auth/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Redirect("/login");
}).AllowAnonymous();

app.MapRazorPages();
app.MapBlazorHub();
app.MapFallbackToPage("/_Host").RequireAuthorization();

app.Run();

