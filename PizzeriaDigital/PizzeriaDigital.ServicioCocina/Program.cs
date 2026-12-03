using System.Net;
using System.Net.Sockets;
using PizzeriaDigital.Shared.Configuracion;
using PizzeriaDigital.Shared.Sockets;

// El puerto sale de Shared/Configuracion/Puertos.cs (no se cambia acá).
const int Puerto = Puertos.Cocina;

var listener = new TcpListener(IPAddress.Any, Puerto);
listener.Start();

Console.WriteLine("======================================");
Console.WriteLine(" 🍕 Servicio de COCINA");
Console.WriteLine($" Escuchando en el puerto {Puerto}");
Console.WriteLine(" Preparando pedidos");
Console.WriteLine("======================================");

var random = new Random();

while (true)
{
    TcpClient clienteConectado;
    try
    {
        clienteConectado = await listener.AcceptTcpClientAsync();
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[Cocina] Error aceptando conexión: {ex.Message}");
        continue;
    }

    // Cada pedido se procesa por su cuenta (sin "await"), para poder
    // preparar varios a la vez sin bloquear la espera de nuevos pedidos.
    _ = ManejarPedidoAsync(clienteConectado, random);
}

static async Task ManejarPedidoAsync(TcpClient clienteConectado, Random random)
{
    using (clienteConectado)
    using (var stream = clienteConectado.GetStream())
    {
        int pedidoId = 0;
        try
        {
            var mensaje = await SocketProtocolo.RecibirMensajeAsync(stream);
            pedidoId = mensaje.PedidoId;

            if (mensaje.Tipo != TipoMensaje.DelegarPreparacion)
            {
                Console.WriteLine($"[Cocina] Mensaje inesperado ({mensaje.Tipo}), se descarta la conexión.");
                return;
            }

            Console.WriteLine($"[Cocina] 📥 Pedido {pedidoId} recibido. Confirmando inicio...");
            await SocketProtocolo.EnviarMensajeAsync(stream, new MensajeSocket(TipoMensaje.AckPreparacion, pedidoId));

            var segundos = random.Next(3, 8);
            Console.WriteLine($"[Cocina] 🔥 Preparando pedido {pedidoId} (demora simulada: {segundos}s)...");
            await Task.Delay(TimeSpan.FromSeconds(segundos));

            await SocketProtocolo.EnviarMensajeAsync(stream, new MensajeSocket(TipoMensaje.PedidoListo, pedidoId));
            Console.WriteLine($"[Cocina] ✅ Pedido {pedidoId} listo para reparto.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Cocina] ❌ Error inesperado atendiendo el pedido {pedidoId}: {ex.Message}");
        }
    }
}
