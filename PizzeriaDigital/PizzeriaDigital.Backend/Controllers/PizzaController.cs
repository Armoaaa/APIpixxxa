using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PizzeriaDigital.Backend.Repositorios;
using PizzeriaDigital.Shared.Dtos;
using PizzeriaDigital.Shared.Models;

namespace PizzeriaDigital.Backend.Controllers;

[ApiController]
[Route("api/pizzas")]
public class PizzaController : ControllerBase
{
    private readonly PizzaRepository _pizzaRepository;

    public PizzaController(PizzaRepository pizzaRepository)
    {
        _pizzaRepository = pizzaRepository;
    }

    [HttpGet]
    public async Task<ActionResult<List<Pizza>>> ObtenerTodas()
    {
        List<Pizza> pizzas = await _pizzaRepository.ObtenerTodas();

        return Ok(pizzas);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Pizza>> Obtener(int id)
    {
        Pizza? pizza = await _pizzaRepository.Obtener(id);

        if (pizza == null)
        {
            return NotFound();
        }

        return Ok(pizza);
    }

    [Authorize(Roles = "Administrador")]
    [HttpPost]
    public async Task<ActionResult<Pizza>> Crear(
        [FromBody] CrearPizzaRequest solicitud)
    {
        List<string> ingredientes = solicitud.Ingredientes
            .Select(ingrediente => ingrediente?.Trim() ?? string.Empty)
            .Where(ingrediente => ingrediente.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (ingredientes.Count == 0)
        {
            return BadRequest(new { mensaje = "Ingresá al menos un ingrediente." });
        }

        if (ingredientes.Any(ingrediente => ingrediente.Length > 100))
        {
            return BadRequest(new
            {
                mensaje = "Cada ingrediente debe tener como máximo 100 caracteres."
            });
        }

        Pizza pizza = await _pizzaRepository.Crear(
            solicitud.Nombre.Trim(),
            solicitud.Tamano.Trim(),
            solicitud.Precio,
            ingredientes);

        return CreatedAtAction(nameof(Obtener), new { id = pizza.Id }, pizza);
    }
}