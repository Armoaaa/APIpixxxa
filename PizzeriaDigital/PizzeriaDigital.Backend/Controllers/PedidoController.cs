using Microsoft.AspNetCore.Mvc;
using PizzeriaDigital.Backend.Repositorios;
using PizzeriaDigital.Shared.Models;
using PizzeriaDigital.Backend.Servicios;

namespace PizzeriaDigital.Backend.Controllers;

[ApiController]
[Route("api/pedidos")]
public class PedidoController : ControllerBase
{
    private readonly PedidoRepository _pedidoRepository;
    private readonly OrquestadorPedidos _orquestadorPedidos;
    private readonly SesionService _sesiones;

    public PedidoController(
        PedidoRepository pedidoRepository,
        OrquestadorPedidos orquestadorPedidos,
        SesionService sesiones)
    {
        _pedidoRepository = pedidoRepository;
        _orquestadorPedidos = orquestadorPedidos;
        _sesiones = sesiones;
    }

    [HttpPost]
    public async Task<ActionResult<Pedido>> Crear([FromBody] Pedido pedido)
    {
        int? clienteAutenticado = ClienteActual();
        if (clienteAutenticado is null) return Unauthorized(new { mensaje = "Iniciá sesión para confirmar y ver tus pedidos." });
        Pedido nuevoPedido = await _pedidoRepository.Crear(
            clienteAutenticado.Value,
            pedido.Items);

        return CreatedAtAction(
            nameof(Obtener),
            new { id = nuevoPedido.Id },
            nuevoPedido);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Pedido>> Obtener(int id)
    {
        int? clienteAutenticado = ClienteActual();
        if (clienteAutenticado is null) return Unauthorized(new { mensaje = "Iniciá sesión para consultar tus pedidos." });
        Pedido? pedido = await _pedidoRepository.Obtener(id);

        if (pedido == null)
        {
            return NotFound();
        }

        return pedido.ClienteId != clienteAutenticado ? NotFound() : Ok(pedido);
    }

    private int? ClienteActual() => _sesiones.ClienteId(Request.Headers.Authorization.ToString().Replace("Bearer ", "", StringComparison.OrdinalIgnoreCase));
}
