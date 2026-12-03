using MySqlConnector;
using PizzeriaDigital.Shared.Models;
using System.Data;

namespace PizzeriaDigital.Backend.Repositorios;

public sealed record ClienteConCredenciales(Cliente Cliente, string PasswordHash);

public class ClienteRepository
{
    private readonly string _connectionString;

    public ClienteRepository(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("5to_PizzeriaDigital")
            ?? throw new InvalidOperationException(
                "No se encontró la cadena de conexión PizzeriaDigital.");
    }

    public async Task<Cliente> Crear(string nombre, string? telefono, string direccion)
    {
        await using MySqlConnection conexion = new MySqlConnection(_connectionString);
        await conexion.OpenAsync();

        await using MySqlCommand comando = new MySqlCommand("CrearCliente", conexion)
        {
            CommandType = CommandType.StoredProcedure
        };
        comando.Parameters.AddWithValue("@p_Nombre", nombre);
        comando.Parameters.AddWithValue("@p_Telefono", telefono ?? string.Empty);
        comando.Parameters.AddWithValue("@p_Direccion", direccion);

        await using MySqlDataReader reader = await comando.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            throw new InvalidOperationException("No se pudo crear el cliente.");
        }

        return LeerCliente(reader);
    }

    public async Task<Cliente> Registrar(
        string nombre,
        string email,
        string passwordHash,
        string? telefono,
        string direccion)
    {
        await using MySqlConnection conexion = new MySqlConnection(_connectionString);
        await conexion.OpenAsync();

        await using MySqlCommand comando = new MySqlCommand(
            "RegistrarCliente",
            conexion)
        {
            CommandType = CommandType.StoredProcedure
        };
        comando.Parameters.AddWithValue("@p_Nombre", nombre);
        comando.Parameters.AddWithValue("@p_Email", email);
        comando.Parameters.AddWithValue("@p_PasswordHash", passwordHash);
        comando.Parameters.AddWithValue("@p_Telefono", telefono ?? string.Empty);
        comando.Parameters.AddWithValue("@p_Direccion", direccion);

        await using MySqlDataReader reader = await comando.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            throw new InvalidOperationException("No se pudo registrar la cuenta.");
        }

        return LeerCliente(reader);
    }

    public async Task<ClienteConCredenciales?> ObtenerPorEmail(string email)
    {
        await using MySqlConnection conexion = new MySqlConnection(_connectionString);
        await conexion.OpenAsync();

        await using MySqlCommand comando = new MySqlCommand(
            "ObtenerClientePorEmail",
            conexion)
        {
            CommandType = CommandType.StoredProcedure
        };
        comando.Parameters.AddWithValue("@p_Email", email);

        await using MySqlDataReader reader = await comando.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        if (reader.IsDBNull("PasswordHash"))
        {
            return null;
        }

        return new ClienteConCredenciales(
            LeerCliente(reader),
            reader.GetString("PasswordHash"));
    }

    public async Task<Cliente?> Obtener(int id)
    {
        await using MySqlConnection conexion = new MySqlConnection(_connectionString);
        await conexion.OpenAsync();

        await using MySqlCommand comando = new MySqlCommand("ObtenerCliente", conexion)
        {
            CommandType = CommandType.StoredProcedure
        };
        comando.Parameters.AddWithValue("@p_Id", id);

        await using MySqlDataReader reader = await comando.ExecuteReaderAsync();
        return await reader.ReadAsync() ? LeerCliente(reader) : null;
    }

    public async Task<List<Cliente>> ObtenerTodos(
        CancellationToken cancellationToken = default)
    {
        List<Cliente> clientes = new List<Cliente>();

        await using MySqlConnection conexion = new MySqlConnection(_connectionString);
        await conexion.OpenAsync(cancellationToken);

        await using MySqlCommand comando = new MySqlCommand(
            "ObtenerClientes",
            conexion)
        {
            CommandType = CommandType.StoredProcedure
        };

        await using MySqlDataReader reader =
            await comando.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            clientes.Add(LeerCliente(reader));
        }

        return clientes;
    }

    private static Cliente LeerCliente(MySqlDataReader reader)
    {
        return new Cliente
        {
            Id = reader.GetInt32("Id"),
            Nombre = reader.GetString("Nombre"),
            Telefono = reader.GetString("Telefono"),
            Direccion = reader.GetString("Direccion"),
            Email = reader.IsDBNull("Email") ? string.Empty : reader.GetString("Email"),
            Rol = reader.IsDBNull("Rol") ? "Cliente" : reader.GetString("Rol")
        };
    }
}
