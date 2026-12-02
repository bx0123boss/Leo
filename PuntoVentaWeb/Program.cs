using PuntoVentaWeb.Data;
using PuntoVentaWeb.Services;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(opciones =>
{
    opciones.ListenAnyIP(5000);
});
// Add services to the container.
builder.Services.AddRazorPages();
builder.Services.AddServerSideBlazor();
builder.Services.AddScoped<PuntoVentaWeb.Services.CotizacionService>();
builder.Services.AddScoped<PuntoVentaWeb.Services.VentaService>();
builder.Services.AddScoped<PuntoVentaWeb.Services.ImpresionPosService>();
builder.Services.AddScoped<PuntoVentaWeb.Services.EmailService>();
builder.Services.AddScoped<PuntoVentaWeb.Services.ClienteService>();
builder.Services.AddScoped<PuntoVentaWeb.Services.ConfiguracionService>();
builder.Services.AddScoped<PuntoVentaWeb.Services.ProduccionService>();
builder.Services.AddScoped<AgendaService>();
builder.Services.AddScoped<ReporteVentasService>();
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

app.MapBlazorHub();
app.MapFallbackToPage("/_Host");

app.Run();

