using System.Net.WebSockets;
using WebSocketServer.Services;

namespace WebSocketServer.Handlers;

/// <summary>
/// DSE WebSocket 處理器
/// </summary>
public class DseWebSocketHandler
{
    private readonly DseBroadcastService _broadcastService;
    private readonly ILogger<DseWebSocketHandler> _logger;

    public DseWebSocketHandler(
        DseBroadcastService broadcastService,
        ILogger<DseWebSocketHandler> logger)
    {
        _broadcastService = broadcastService;
        _logger = logger;
    }

    public async Task HandleAsync(WebSocket webSocket)
    {
        _broadcastService.AddClient(webSocket);

        try
        {
            var buffer = new byte[1024 * 4];
            
            while (webSocket.State == WebSocketState.Open)
            {
                var result = await webSocket.ReceiveAsync(
                    new ArraySegment<byte>(buffer),
                    CancellationToken.None);

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await webSocket.CloseAsync(
                        WebSocketCloseStatus.NormalClosure,
                        "Client requested close",
                        CancellationToken.None);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[DSE] WebSocket 錯誤");
        }
        finally
        {
            _broadcastService.RemoveClient(webSocket);
        }
    }
}
