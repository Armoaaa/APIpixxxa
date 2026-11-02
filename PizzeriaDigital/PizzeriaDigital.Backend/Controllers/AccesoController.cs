using Microsoft.AspNetCore.Mvc;
using PizzeriaDigital.Backend.Repositorios;
using PizzeriaDigital.Backend.Servicios;

namespace PizzeriaDigital.Backend.Controllers;

[ApiController, Route("api/acceso")]
public class AccesoController(SesionService sesiones, ClienteRepository clientes, PedidoRepository pedidos) : ControllerBase
{
    public record Registro(string Nombre, string Email, string Password, string Telefono, string Direccion);
    public record LoginRequest(string Email, string Password);

    [HttpPost("registro")]
    public async Task<IActionResult> Registrar(Registro datos)
    {
        try
        {
            var (cliente, token) = await sesiones.Registrar(datos.Nombre.Trim(), datos.Email.Trim(), datos.Password, datos.Telefono.Trim(), datos.Direccion.Trim());
            return Ok(new { token, cliente });
        }
        catch (ArgumentException e) { return BadRequest(new { mensaje = e.Message }); }
        catch (InvalidOperationException e) { return Conflict(new { mensaje = e.Message }); }
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest datos)
    {
        var sesion = await sesiones.Iniciar(datos.Email.Trim(), datos.Password);
        return sesion is null
            ? Unauthorized(new { mensaje = "Correo o contraseña incorrectos." })
            : Ok(new { token = sesion.Value.Token, cliente = sesion.Value.Cliente });
    }

    [HttpGet("yo")]
    public async Task<IActionResult> Yo() { var id = ClienteActual(); if (id is null) return Unauthorized(); var cliente = await clientes.Obtener(id.Value); return cliente is null ? NotFound() : Ok(cliente); }

    [HttpGet("pedidos")]
    public async Task<IActionResult> MisPedidos() { var id = ClienteActual(); return id is null ? Unauthorized() : Ok(await pedidos.ObtenerDeCliente(id.Value)); }

    private int? ClienteActual() => sesiones.ClienteId(Request.Headers.Authorization.ToString().Replace("Bearer ", "", StringComparison.OrdinalIgnoreCase));
}
