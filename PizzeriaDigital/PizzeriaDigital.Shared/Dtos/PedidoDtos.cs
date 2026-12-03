namespace PizzeriaDigital.Shared.Dtos;

using System.ComponentModel.DataAnnotations;

/// <summary>Body para POST /api/clientes</summary>
public record ClienteRequest(string Nombre, string? Telefono, string Direccion);

/// <summary>Una línea del pedido tal como la manda el cliente (solo id + cantidad)</summary>
public sealed class ItemPedidoRequest
{
    public ItemPedidoRequest()
    {
    }

    public ItemPedidoRequest(int pizzaId, int cantidad)
    {
        PizzaId = pizzaId;
        Cantidad = cantidad;
    }

    [Range(1, int.MaxValue)]
    public int PizzaId { get; init; }

    [Range(1, 100)]
    public int Cantidad { get; init; }
}

/// <summary>Body para POST /api/pedidos</summary>
public sealed class CrearPedidoRequest
{
    public CrearPedidoRequest()
    {
    }

    public CrearPedidoRequest(List<ItemPedidoRequest> items)
    {
        Items = items;
    }

    [Required, MinLength(1)]
    public List<ItemPedidoRequest> Items { get; init; } = new();
}

public sealed class CrearPedidoAdministradorRequest
{
    [Range(1, int.MaxValue)]
    public int ClienteId { get; init; }

    [Required, MinLength(1)]
    public List<ItemPedidoRequest> Items { get; init; } = new();
}

public sealed class RegistrarClienteRequest
{
    [Required, StringLength(150)]
    public string Nombre { get; init; } = string.Empty;

    [Required, EmailAddress, StringLength(254)]
    public string Email { get; init; } = string.Empty;

    [Required, MinLength(8), StringLength(100)]
    public string Password { get; init; } = string.Empty;

    [StringLength(50)]
    public string? Telefono { get; init; }

    [Required, StringLength(250)]
    public string Direccion { get; init; } = string.Empty;
}

public sealed class IniciarSesionRequest
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; init; } = string.Empty;

    [Required]
    public string Password { get; init; } = string.Empty;
}

public sealed class CrearPizzaRequest
{
    [Required, StringLength(100)]
    public string Nombre { get; init; } = string.Empty;

    [Required, StringLength(50)]
    public string Tamano { get; init; } = string.Empty;

    [Range(
        typeof(decimal),
        "0.01",
        "99999999",
        ParseLimitsInInvariantCulture = true)]
    public decimal Precio { get; init; }

    [Required, MinLength(1)]
    public List<string> Ingredientes { get; init; } = new();
}

/// <summary>
/// Forma estándar de error que devuelve la API (a diferencia de APIs
/// públicas como reqres.in, siempre viaja con un mensaje explícito).
/// </summary>
public record ErrorResponse(string Error, string Mensaje, int Codigo);
