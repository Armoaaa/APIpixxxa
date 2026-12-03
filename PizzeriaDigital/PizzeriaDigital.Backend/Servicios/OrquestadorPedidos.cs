using System.Net.Sockets;
using PizzeriaDigital.Backend.Repositorios;
using PizzeriaDigital.Shared.Configuracion;
using PizzeriaDigital.Shared.Models;
using PizzeriaDigital.Shared.Sockets;

namespace PizzeriaDigital.Backend.Servicios;

/// <summary>
/// Se encarga de llevar un pedido de punta a punta:
///   1) Le pide a la COCINA que lo prepare.
///   2) Le pide al REPARTO que lo entregue.
///   3) Lo marca como entregado.
///
/// Si un servicio no responde, reintenta hasta 3 veces esperando
/// cada vez el doble de tiempo (1s, 2s, 4s). El pedido completo tiene
/// un límite de procesamiento de dos minutos.
/// </summary>
public class OrquestadorPedidos
{
    private readonly PedidoRepository _pedidos;

    private const int MaxIntentos = 3;
    private const int SegundosParaConectar = 5;
    private const int SegundosParaTerminarTarea = 30;
    private static readonly TimeSpan TiempoMaximoPedido = TimeSpan.FromMinutes(2);

    public OrquestadorPedidos(PedidoRepository pedidos)
    {
        _pedidos = pedidos;
    }

    public async Task ProcesarPedidoAsync(int pedidoId)
    {
        using CancellationTokenSource limitePedido =
            new CancellationTokenSource(TiempoMaximoPedido);

        try
        {
            await PedirTareaAsync(
                servicio: "Cocina",
                puerto: Puertos.Cocina,
                pedidoId: pedidoId,
                mensajePedido: TipoMensaje.DelegarPreparacion,
                mensajeConfirmacion: TipoMensaje.AckPreparacion,
                mensajeResultado: TipoMensaje.PedidoListo,
                estadoMientrasTanto: EstadoPedido.EnPreparacion,
                cancellationToken: limitePedido.Token);

            await PedirTareaAsync(
                servicio: "Reparto",
                puerto: Puertos.Reparto,
                pedidoId: pedidoId,
                mensajePedido: TipoMensaje.DelegarEntrega,
                mensajeConfirmacion: TipoMensaje.AckEntrega,
                mensajeResultado: TipoMensaje.PedidoEntregado,
                estadoMientrasTanto: EstadoPedido.EnViaje,
                cancellationToken: limitePedido.Token);

            limitePedido.Token.ThrowIfCancellationRequested();
            await _pedidos.ActualizarEstado(
                pedidoId,
                EstadoPedido.Entregado,
                limitePedido.Token);

            Console.WriteLine(
                $"[Backend] ✅ Pedido {pedidoId} entregado con éxito.");
        }
        catch (OperationCanceledException) when (limitePedido.IsCancellationRequested)
        {
            const string mensaje =
                "El procesamiento del pedido superó el límite de 2 minutos.";

            Console.WriteLine($"[Backend] ⏱️ Pedido {pedidoId}: {mensaje}");
            await _pedidos.MarcarError(pedidoId, mensaje);
        }
        catch (Exception ex)
        {
            Console.WriteLine(
                $"[Backend] ❌ Pedido {pedidoId} no pudo completarse: {ex.Message}");

            await _pedidos.MarcarError(
                pedidoId,
                ex.Message);
        }
    }

    private async Task PedirTareaAsync(
        string servicio,
        int puerto,
        int pedidoId,
        TipoMensaje mensajePedido,
        TipoMensaje mensajeConfirmacion,
        TipoMensaje mensajeResultado,
        EstadoPedido estadoMientrasTanto,
        CancellationToken cancellationToken)
    {
        int segundosDeEspera = 1;
        Exception? ultimoError = null;

        for (int intento = 1; intento <= MaxIntentos; intento++)
        {
            try
            {
                using TcpClient cliente = new TcpClient();

                using CancellationTokenSource limiteInicio =
                    CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                limiteInicio.CancelAfter(TimeSpan.FromSeconds(SegundosParaConectar));

                await cliente.ConnectAsync(
                    Puertos.Servidor,
                    puerto,
                    limiteInicio.Token);

                using NetworkStream stream = cliente.GetStream();

                await SocketProtocolo.EnviarMensajeAsync(
                    stream,
                    new MensajeSocket(mensajePedido, pedidoId),
                    limiteInicio.Token);

                Console.WriteLine(
                    $"[Backend] Pedido {pedidoId}: enviado a {servicio} " +
                    $"(intento {intento}/{MaxIntentos})");

                MensajeSocket confirmacion =
                    await SocketProtocolo.RecibirMensajeAsync(
                        stream,
                        limiteInicio.Token);

                if (confirmacion.Tipo != mensajeConfirmacion ||
                    confirmacion.PedidoId != pedidoId)
                {
                    throw new InvalidOperationException(
                        $"Respuesta inesperada de {servicio}: " +
                        $"{confirmacion.Tipo}");
                }

                await _pedidos.ActualizarEstado(
                    pedidoId,
                    estadoMientrasTanto,
                    cancellationToken);

                Console.WriteLine(
                    $"[Backend] Pedido {pedidoId}: {servicio} empezó. " +
                    $"Estado -> {estadoMientrasTanto}");

                using CancellationTokenSource limiteTarea =
                    CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                limiteTarea.CancelAfter(TimeSpan.FromSeconds(SegundosParaTerminarTarea));

                MensajeSocket resultado =
                    await SocketProtocolo.RecibirMensajeAsync(
                        stream,
                        limiteTarea.Token);

                if (resultado.Tipo != mensajeResultado ||
                    resultado.PedidoId != pedidoId)
                {
                    throw new InvalidOperationException(
                        $"Resultado inesperado de {servicio}: " +
                        $"{resultado.Tipo}");
                }

                Console.WriteLine(
                    $"[Backend] Pedido {pedidoId}: " +
                    $"{servicio} terminó su tarea.");

                return;
            }
            catch (SocketException ex)
            {
                ultimoError = ex;
            }
            catch (IOException ex)
            {
                ultimoError = ex;
            }
            catch (OperationCanceledException ex) when (cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException(
                    $"El pedido {pedidoId} superó el límite de 2 minutos.",
                    ex,
                    cancellationToken);
            }
            catch (OperationCanceledException ex)
            {
                ultimoError = ex;
            }

            Console.WriteLine(
                $"[Backend] ⚠️ Intento {intento}/{MaxIntentos} " +
                $"falló con {servicio} (pedido {pedidoId}): " +
                $"{ultimoError?.Message}");

            if (intento < MaxIntentos)
            {
                await Task.Delay(
                    TimeSpan.FromSeconds(segundosDeEspera),
                    cancellationToken);

                segundosDeEspera *= 2;
            }
        }

        throw new InvalidOperationException(
            $"No se pudo contactar al servicio de {servicio} " +
            $"tras {MaxIntentos} intentos.",
            ultimoError);
    }
}