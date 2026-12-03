using MySqlConnector;
using PizzeriaDigital.Shared.Models;
using System.Data;
using System.Text.Json;

namespace PizzeriaDigital.Backend.Repositorios;

public class PedidoRepository
{
    private readonly string _connectionString;

    public PedidoRepository(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("PizzeriaDigital")
            ?? throw new InvalidOperationException(
                "No se encontró la cadena de conexión PizzeriaDigital.");
    }

    public async Task<Pedido> Crear(
        int clienteId,
        List<ItemPedido> items,
        bool confirmadoPorAdmin = false,
        CancellationToken cancellationToken = default)
    {
        await using MySqlConnection conexion = new MySqlConnection(_connectionString);
        await conexion.OpenAsync(cancellationToken);

        await using MySqlCommand comando = new MySqlCommand(
            "CrearPedido",
            conexion);

        comando.CommandType = CommandType.StoredProcedure;

        comando.Parameters.AddWithValue("@p_ClienteId", clienteId);

        string itemsJson = JsonSerializer.Serialize(
            items.Select(item => new
            {
                item.PizzaId,
                item.Cantidad
            }));

        comando.Parameters.AddWithValue("@p_Items", itemsJson);
        comando.Parameters.AddWithValue(
            "@p_ConfirmadoPorAdmin",
            confirmadoPorAdmin);

        await using MySqlDataReader reader =
            await comando.ExecuteReaderAsync(cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new Exception("No se pudo crear el pedido.");
        }

        Pedido pedido = new Pedido
        {
            Id = reader.GetInt32("Id"),
            ClienteId = reader.GetInt32("ClienteId"),
            FechaCreacion = LeerFechaUtc(reader, "FechaCreacion"),
            Estado = (EstadoPedido)reader.GetInt32("Estado"),
            ConfirmadoPorAdmin = reader.GetBoolean("ConfirmadoPorAdmin"),
            ConError = reader.GetBoolean("ConError"),
            UltimoError = reader.IsDBNull("UltimoError")
                ? null
                : reader.GetString("UltimoError"),
            Items = new List<ItemPedido>()
        };

        await reader.NextResultAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            ItemPedido item = new ItemPedido
            {
                PizzaId = reader.GetInt32("PizzaId"),
                NombrePizza = reader.GetString("NombrePizza"),
                Cantidad = reader.GetInt32("Cantidad"),
                Subtotal = reader.GetDecimal("Subtotal"),
                FechaHoraPedido = LeerFechaUtc(reader, "FechaHoraPedido"),
                FechaHoraEntregaEstimada = LeerFechaUtc(reader, "FechaHoraEntregaEstimada")
            };

            pedido.Items.Add(item);
        }

        return pedido;
    }

    public async Task<Pedido?> Obtener(int id)
    {
        await using MySqlConnection conexion = new MySqlConnection(_connectionString);
        await conexion.OpenAsync();

        await using MySqlCommand comando = new MySqlCommand(
            "ObtenerPedido",
            conexion);

        comando.CommandType = CommandType.StoredProcedure;

        comando.Parameters.AddWithValue("@p_Id", id);

        await using MySqlDataReader reader = await comando.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
        {
            return null;
        }

        Pedido pedido = new Pedido
        {
            Id = reader.GetInt32("Id"),
            ClienteId = reader.GetInt32("ClienteId"),
            FechaCreacion = LeerFechaUtc(reader, "FechaCreacion"),
            Estado = (EstadoPedido)reader.GetInt32("Estado"),
            ConfirmadoPorAdmin = reader.GetBoolean("ConfirmadoPorAdmin"),
            ConError = reader.GetBoolean("ConError"),
            UltimoError = reader.IsDBNull("UltimoError")
                ? null
                : reader.GetString("UltimoError"),
            Items = new List<ItemPedido>()
        };

        await reader.NextResultAsync();

        while (await reader.ReadAsync())
        {
            ItemPedido item = new ItemPedido
            {
                PizzaId = reader.GetInt32("PizzaId"),
                NombrePizza = reader.GetString("NombrePizza"),
                Cantidad = reader.GetInt32("Cantidad"),
                Subtotal = reader.GetDecimal("Subtotal"),
                FechaHoraPedido = LeerFechaUtc(reader, "FechaHoraPedido"),
                FechaHoraEntregaEstimada = LeerFechaUtc(reader, "FechaHoraEntregaEstimada")
            };

            pedido.Items.Add(item);
        }

        return pedido;
    }

    public async Task<List<Pedido>> ObtenerPorCliente(int clienteId)
    {
        List<Pedido> pedidos = new List<Pedido>();
        Dictionary<int, Pedido> pedidosPorId = new Dictionary<int, Pedido>();

        await using MySqlConnection conexion = new MySqlConnection(_connectionString);
        await conexion.OpenAsync();

        await using MySqlCommand comando = new MySqlCommand(
            "ObtenerPedidosCliente",
            conexion)
        {
            CommandType = CommandType.StoredProcedure
        };
        comando.Parameters.AddWithValue("@p_ClienteId", clienteId);

        await using MySqlDataReader reader = await comando.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            int pedidoId = reader.GetInt32("Id");
            if (!pedidosPorId.TryGetValue(pedidoId, out Pedido? pedido))
            {
                pedido = new Pedido
                {
                    Id = pedidoId,
                    ClienteId = reader.GetInt32("ClienteId"),
                    FechaCreacion = LeerFechaUtc(reader, "FechaCreacion"),
                    Estado = (EstadoPedido)reader.GetInt32("Estado"),
                    ConfirmadoPorAdmin = reader.GetBoolean("ConfirmadoPorAdmin"),
                    ConError = reader.GetBoolean("ConError"),
                    UltimoError = reader.IsDBNull("UltimoError")
                        ? null
                        : reader.GetString("UltimoError"),
                    Items = new List<ItemPedido>()
                };
                pedidosPorId.Add(pedidoId, pedido);
                pedidos.Add(pedido);
            }

            pedido.Items.Add(new ItemPedido
            {
                PizzaId = reader.GetInt32("PizzaId"),
                NombrePizza = reader.GetString("NombrePizza"),
                Cantidad = reader.GetInt32("Cantidad"),
                Subtotal = reader.GetDecimal("Subtotal"),
                FechaHoraPedido = LeerFechaUtc(reader, "FechaHoraPedido"),
                FechaHoraEntregaEstimada = LeerFechaUtc(reader, "FechaHoraEntregaEstimada")
            });
        }

        return pedidos;
    }

    public async Task<List<Pedido>> ObtenerParaAdministracion(
        CancellationToken cancellationToken = default)
    {
        List<Pedido> pedidos = new List<Pedido>();
        Dictionary<int, Pedido> pedidosPorId = new Dictionary<int, Pedido>();

        await using MySqlConnection conexion = new MySqlConnection(_connectionString);
        await conexion.OpenAsync(cancellationToken);

        await using MySqlCommand comando = new MySqlCommand(
            "ObtenerPedidosAdministracion",
            conexion)
        {
            CommandType = CommandType.StoredProcedure
        };

        await using MySqlDataReader reader =
            await comando.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            int pedidoId = reader.GetInt32("Id");
            if (!pedidosPorId.TryGetValue(pedidoId, out Pedido? pedido))
            {
                pedido = new Pedido
                {
                    Id = pedidoId,
                    ClienteId = reader.GetInt32("ClienteId"),
                    ClienteNombre = reader.GetString("ClienteNombre"),
                    ClienteEmail = reader.IsDBNull("ClienteEmail")
                        ? null
                        : reader.GetString("ClienteEmail"),
                    FechaCreacion = LeerFechaUtc(reader, "FechaCreacion"),
                    Estado = (EstadoPedido)reader.GetInt32("Estado"),
                    ConfirmadoPorAdmin = reader.GetBoolean("ConfirmadoPorAdmin"),
                    ConError = reader.GetBoolean("ConError"),
                    UltimoError = reader.IsDBNull("UltimoError")
                        ? null
                        : reader.GetString("UltimoError"),
                    Items = new List<ItemPedido>()
                };
                pedidosPorId.Add(pedidoId, pedido);
                pedidos.Add(pedido);
            }

            pedido.Items.Add(new ItemPedido
            {
                PizzaId = reader.GetInt32("PizzaId"),
                NombrePizza = reader.GetString("NombrePizza"),
                Cantidad = reader.GetInt32("Cantidad"),
                Subtotal = reader.GetDecimal("Subtotal"),
                FechaHoraPedido = LeerFechaUtc(reader, "FechaHoraPedido"),
                FechaHoraEntregaEstimada = LeerFechaUtc(
                    reader,
                    "FechaHoraEntregaEstimada")
            });
        }

        return pedidos;
    }

    public async Task<bool> ConfirmarPorAdministrador(
        int id,
        CancellationToken cancellationToken = default)
    {
        await using MySqlConnection conexion = new MySqlConnection(_connectionString);
        await conexion.OpenAsync(cancellationToken);

        await using MySqlCommand comando = new MySqlCommand(
            "ConfirmarPedidoAdministrador",
            conexion)
        {
            CommandType = CommandType.StoredProcedure
        };
        comando.Parameters.AddWithValue("@p_Id", id);

        await using MySqlDataReader reader =
            await comando.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) &&
            reader.GetInt32("FilasAfectadas") == 1;
    }

    public async Task ActualizarEstado(
        int id,
        EstadoPedido nuevoEstado,
        CancellationToken cancellationToken = default)
    {
        await using MySqlConnection conexion = new MySqlConnection(_connectionString);
        await conexion.OpenAsync(cancellationToken);

        await using MySqlCommand comando = new MySqlCommand(
            "ActualizarEstado",
            conexion);

        comando.CommandType = CommandType.StoredProcedure;

        comando.Parameters.AddWithValue("@p_Id", id);
        comando.Parameters.AddWithValue(
            "@p_NuevoEstado",
            (int)nuevoEstado);

        await comando.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task MarcarError(
        int id,
        string mensaje)
    {
        await using MySqlConnection conexion = new MySqlConnection(_connectionString);
        await conexion.OpenAsync();

        await using MySqlCommand comando = new MySqlCommand(
            "MarcarError",
            conexion);

        comando.CommandType = CommandType.StoredProcedure;

        comando.Parameters.AddWithValue("@p_Id", id);
        comando.Parameters.AddWithValue("@p_Mensaje", mensaje);

        await comando.ExecuteNonQueryAsync();
    }

    private static DateTime LeerFechaUtc(MySqlDataReader reader, string columna)
    {
        return DateTime.SpecifyKind(reader.GetDateTime(columna), DateTimeKind.Utc);
    }
}