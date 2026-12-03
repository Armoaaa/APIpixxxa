namespace PizzeriaDigital.Shared.Models;

/// <summary>Cliente registrado en la pizzería.</summary>
public class Cliente
{
    public int Id { get; init; }
    public string Nombre { get; init; } = string.Empty;
    public string Telefono { get; init; } = string.Empty;
    public string Direccion { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Rol { get; init; } = "Cliente";
}
