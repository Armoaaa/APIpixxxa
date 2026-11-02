using PizzeriaDigital.Backend.Repositorios;
using PizzeriaDigital.Shared.Models;

namespace PizzeriaDigital.Backend.Servicios;

public class SesionService
{
    private readonly ClienteRepository _clienteRepository;
    private readonly Dictionary<string, int> _sesiones = new();

    public SesionService(ClienteRepository clienteRepository)
    {
        _clienteRepository = clienteRepository;
    }

    public async Task<(Cliente Cliente, string Token)> Registrar(string nombre, string email, string password, string telefono, string direccion)
    {
        if (password.Length < 8) throw new ArgumentException("La contraseña debe tener al menos 8 caracteres.");
        Cliente cliente = await _clienteRepository.Registrar(nombre, email, password, telefono, direccion);
        return (cliente, CrearSesion(cliente.Id));
    }

    public async Task<(Cliente Cliente, string Token)?> Iniciar(string email, string password)
    {
        Cliente? cliente = await _clienteRepository.IniciarSesion(email, password);
        if (cliente == null) return null;
        return (cliente, CrearSesion(cliente.Id));
    }

    public int? ClienteId(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        return _sesiones.TryGetValue(token, out int clienteId) ? clienteId : null;
    }

    private string CrearSesion(int clienteId)
    {
        string token = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        _sesiones[token] = clienteId;
        return token;
    }
}
