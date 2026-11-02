namespace PizzeriaDigital.Shared.Models;

/// <summary>Perfil público del cliente, sin credenciales.</summary>
public class Cliente
{
    public int Id { get; init; }
    public string Nombre { get; init; } = string.Empty;
    public string Telefono { get; init; } = string.Empty;
    public string Direccion { get; init; } = string.Empty;
}
