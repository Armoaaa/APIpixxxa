using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PizzeriaDigital.Backend.Repositorios;
using PizzeriaDigital.Backend.Servicios;
using PizzeriaDigital.Shared.Models;
using PizzeriaDigital.Shared.Dtos;

namespace PizzeriaDigital.Backend.Controllers;

[ApiController]
[Route("api/pedidos")]
public class PedidoController : ControllerBase
{
    private readonly PedidoRepository _pedidoRepository;
    private readonly ClienteRepository _clienteRepository;
    private readonly OrquestadorPedidos _orquestadorPedidos;

    public PedidoController(
        PedidoRepository pedidoRepository,
        ClienteRepository clienteRepository,
        OrquestadorPedidos orquestadorPedidos)
    {
        _pedidoRepository = pedidoRepository;
        _clienteRepository = clienteRepository;
        _orquestadorPedidos = orquestadorPedidos;
    }

    [Authorize]
    [HttpPost]
    public async Task<ActionResult<Pedido>> Crear(
        [FromBody] CrearPedidoRequest solicitud,
        CancellationToken cancellationToken)
    {
        if (TienePizzasDuplicadas(solicitud.Items))
        {
            return BadRequest(new
            {
                mensaje = "Cada pizza debe aparecer una sola vez en el pedido."
            });
        }

        if (!int.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out int clienteId))
        {
            return Unauthorized();
        }

        Pedido nuevoPedido = await _pedidoRepository.Crear(
            clienteId,
            solicitud.Items.Select(item => new ItemPedido
            {
                PizzaId = item.PizzaId,
                Cantidad = item.Cantidad
            }).ToList(),
            enviadoACocina: true,
            cancellationToken: cancellationToken);

        _ = _orquestadorPedidos.ProcesarPedidoAsync(nuevoPedido.Id);

        return CreatedAtAction(
            nameof(Obtener),
            new { id = nuevoPedido.Id },
            nuevoPedido);
    }

    [Authorize(Roles = "Administrador")]
    [HttpGet("administracion")]
    public async Task<ActionResult<List<Pedido>>> ObtenerParaAdministracion(
        CancellationToken cancellationToken)
    {
        return Ok(await _pedidoRepository.ObtenerParaAdministracion(
            cancellationToken));
    }

    [Authorize(Roles = "Administrador")]
    [HttpPost("administracion")]
    public async Task<ActionResult<Pedido>> CrearParaCliente(
        [FromBody] CrearPedidoAdministradorRequest solicitud,
        CancellationToken cancellationToken)
    {
        if (TienePizzasDuplicadas(solicitud.Items))
        {
            return BadRequest(new
            {
                mensaje = "Cada pizza debe aparecer una sola vez en el pedido."
            });
        }

        Cliente? cliente = await _clienteRepository.Obtener(solicitud.ClienteId);
        if (cliente is null)
        {
            return NotFound(new { mensaje = "No existe el cliente seleccionado." });
        }

        Pedido nuevoPedido = await _pedidoRepository.Crear(
            solicitud.ClienteId,
            solicitud.Items.Select(item => new ItemPedido
            {
                PizzaId = item.PizzaId,
                Cantidad = item.Cantidad
            }).ToList(),
            enviadoACocina: true,
            cancellationToken: cancellationToken);

        _ = _orquestadorPedidos.ProcesarPedidoAsync(nuevoPedido.Id);

        return CreatedAtAction(
            nameof(Obtener),
            new { id = nuevoPedido.Id },
            nuevoPedido);
    }

    [Authorize(Roles = "Administrador")]
    [HttpPost("{id:int}/confirmar")]
    public async Task<ActionResult<Pedido>> Confirmar(
        int id,
        CancellationToken cancellationToken)
    {
        Pedido? pedido = await _pedidoRepository.Obtener(id);
        if (pedido is null)
        {
            return NotFound();
        }

        if (pedido.Estado != EstadoPedido.EsperaConfirmacion ||
            pedido.ConError ||
            pedido.EnviadoACocina)
        {
            return Conflict(new
            {
                mensaje = "El pedido no está pendiente de confirmación."
            });
        }

        bool confirmado = await _pedidoRepository.ConfirmarPorAdministrador(
            id,
            cancellationToken);
        if (!confirmado)
        {
            return Conflict(new
            {
                mensaje = "El pedido ya fue confirmado o dejó de estar pendiente."
            });
        }

        _ = _orquestadorPedidos.ProcesarPedidoAsync(id);

        Pedido? pedidoConfirmado = await _pedidoRepository.Obtener(id);
        return AcceptedAtAction(
            nameof(Obtener),
            new { id },
            pedidoConfirmado);
    }

    [Authorize]
    [HttpGet("mios")]
    public async Task<ActionResult<List<Pedido>>> ObtenerMios()
    {
        if (!int.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out int clienteId))
        {
            return Unauthorized();
        }

        return Ok(await _pedidoRepository.ObtenerPorCliente(clienteId));
    }

    [Authorize]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<Pedido>> Obtener(int id)
    {
        Pedido? pedido = await _pedidoRepository.Obtener(id);

        if (pedido == null)
        {
            return NotFound();
        }

        bool esAdministrador = User.IsInRole("Administrador");
        bool esPropietario = User.FindFirstValue(ClaimTypes.NameIdentifier) ==
            pedido.ClienteId.ToString();
        if (!esAdministrador && !esPropietario)
        {
            return NotFound();
        }

        return Ok(pedido);
    }

    private static bool TienePizzasDuplicadas(List<ItemPedidoRequest> items)
    {
        return items
            .GroupBy(item => item.PizzaId)
            .Any(grupo => grupo.Count() > 1);
    }
}