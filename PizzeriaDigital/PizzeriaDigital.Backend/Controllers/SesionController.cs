using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using PizzeriaDigital.Backend.Repositorios;
using PizzeriaDigital.Shared.Dtos;
using PizzeriaDigital.Shared.Models;

namespace PizzeriaDigital.Backend.Controllers;

[ApiController]
[Route("api/sesion")]
public class SesionController : ControllerBase
{
    private readonly ClienteRepository _clientes;
    private readonly IPasswordHasher<Cliente> _passwordHasher;

    public SesionController(
        ClienteRepository clientes,
        IPasswordHasher<Cliente> passwordHasher)
    {
        _clientes = clientes;
        _passwordHasher = passwordHasher;
    }

    [HttpPost("registro")]
    public async Task<ActionResult<object>> Registrar(
        [FromBody] RegistrarClienteRequest solicitud)
    {
        string email = solicitud.Email.Trim().ToLowerInvariant();
        Cliente nuevoCliente = new Cliente
        {
            Nombre = solicitud.Nombre.Trim(),
            Email = email
        };
        string passwordHash = _passwordHasher.HashPassword(
            nuevoCliente,
            solicitud.Password);

        try
        {
            Cliente cliente = await _clientes.Registrar(
                nuevoCliente.Nombre,
                email,
                passwordHash,
                solicitud.Telefono?.Trim(),
                solicitud.Direccion.Trim());

            await IniciarSesion(cliente);
            return Created("/api/sesion/actual", DatosPublicos(cliente));
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            return Conflict(new { mensaje = "Ya existe una cuenta con ese email." });
        }
    }

    [HttpPost("login")]
    public async Task<ActionResult<object>> Iniciar(
        [FromBody] IniciarSesionRequest solicitud)
    {
        ClienteConCredenciales? cuenta = await _clientes.ObtenerPorEmail(
            solicitud.Email.Trim().ToLowerInvariant());

        if (cuenta is null ||
            _passwordHasher.VerifyHashedPassword(
                cuenta.Cliente,
                cuenta.PasswordHash,
                solicitud.Password) == PasswordVerificationResult.Failed)
        {
            return Unauthorized(new { mensaje = "Email o contraseña incorrectos." });
        }

        await IniciarSesion(cuenta.Cliente);
        return Ok(DatosPublicos(cuenta.Cliente));
    }

    [Authorize]
    [HttpGet("actual")]
    public IActionResult Actual()
    {
        return Ok(new
        {
            id = User.FindFirstValue(ClaimTypes.NameIdentifier),
            nombre = User.FindFirstValue(ClaimTypes.Name),
            email = User.FindFirstValue(ClaimTypes.Email),
            rol = User.FindFirstValue(ClaimTypes.Role)
        });
    }

    [HttpPost("cerrar")]
    public async Task<IActionResult> Cerrar()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    private async Task IniciarSesion(Cliente cliente)
    {
        List<Claim> claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, cliente.Id.ToString()),
            new Claim(ClaimTypes.Name, cliente.Nombre),
            new Claim(ClaimTypes.Email, cliente.Email),
            new Claim(ClaimTypes.Role, cliente.Rol)
        };

        ClaimsIdentity identidad = new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identidad));
    }

    private static object DatosPublicos(Cliente cliente)
    {
        return new
        {
            id = cliente.Id,
            nombre = cliente.Nombre,
            email = cliente.Email,
            rol = cliente.Rol
        };
    }
}
