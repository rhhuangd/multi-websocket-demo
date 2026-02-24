using System.Net.WebSockets;
using WebSocketServer.Services;

namespace WebSocketServer.Handlers;

/// <summary>
/// YOLO WebSocket 處理器
/// </summary>
public class YoloWebSocketHandler
{
    private readonly YoloBroadcastService _broadcastService;
    private readonly ILogger<YoloWebSocketHandler> _logger;

    public YoloWebSocketHandler(
        YoloBroadcastService broadcastService,
        ILogger<YoloWebSocketHandler> logger)
    {
        _broadcastService = broadcastService;
        _logger = logger;
    }

    /// <summary>
    /// 處理 WebSocket 連線
    /// </summary>
    public async Task HandleAsync(WebSocket webSocket)
    {
        // 將新的客戶端加入廣播服務
        _broadcastService.AddClient(webSocket);

        try
        {
            // 持續接收訊息（這裡主要是保持連線活著）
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
            _logger.LogError(ex, "[YOLO] WebSocket 錯誤");
        }
        finally
        {
            // 連線結束，從廣播服務移除
            _broadcastService.RemoveClient(webSocket);
        }
    }
}
