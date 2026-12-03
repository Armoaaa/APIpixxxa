using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using PizzeriaDigital.Backend.Repositorios;
using PizzeriaDigital.Backend.Servicios;
using PizzeriaDigital.Shared.Configuracion;
using PizzeriaDigital.Shared.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(opciones =>
    {
        opciones.LoginPath = "/pedido.html";
        opciones.AccessDeniedPath = "/index.html";
        opciones.ExpireTimeSpan = TimeSpan.FromMinutes(60);
        opciones.Cookie.HttpOnly = true;
        opciones.Cookie.SameSite = SameSiteMode.Lax;
        opciones.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        opciones.Events.OnRedirectToLogin = contexto =>
        {
            contexto.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
        opciones.Events.OnRedirectToAccessDenied = contexto =>
        {
            contexto.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddSingleton<IPasswordHasher<Cliente>, PasswordHasher<Cliente>>();

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(opciones =>
{
    opciones.SwaggerDoc(
        "v1",
        new Microsoft.OpenApi.Models.OpenApiInfo
        {
            Title = "Pizzería Digital API",
            Version = "v1",
            Description = "API REST de la pizzería."
        });
});

builder.Services.AddSingleton<PizzaRepository>();
builder.Services.AddSingleton<ClienteRepository>();
builder.Services.AddSingleton<PedidoRepository>();

builder.Services.AddSingleton<OrquestadorPedidos>();

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

app.UseSwagger();

app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint(
        "/swagger/v1/swagger.json",
        "Pizzería Digital API v1");
});

app.MapControllers();

// Si entran a http://localhost:9000/
// abrimos la página principal.
app.MapGet("/", () => Results.Redirect("/index.html"));

Console.WriteLine("======================================");
Console.WriteLine(" 🍕 Pizzería Digital - BACKEND");
Console.WriteLine($" Web:     {Puertos.UrlBackend}");
Console.WriteLine($" Swagger: {Puertos.UrlSwagger}");
Console.WriteLine("======================================");

app.Run(Puertos.UrlBackend);