using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Shared;
using Shared.Models;

namespace WebSocketServer.Services;

/// <summary>
/// YOLO 訊息廣播服務 - 使用 BackgroundService 在背景持續運作
/// 
/// BackgroundService 是什麼？
/// - ASP.NET Core 提供的背景任務基礎類別
/// - 會在應用程式啟動時自動執行 ExecuteAsync
/// - 應用程式關閉時會自動停止
/// </summary>
public class YoloBroadcastService : BackgroundService
{
    private readonly MessageChannelService _channelService;
    private readonly ILogger<YoloBroadcastService> _logger;
    
    // 儲存所有連接到 /ws/yolo 的 WebSocket 客戶端
    private readonly List<WebSocket> _clients = new();
    private readonly object _clientsLock = new();

    public YoloBroadcastService(
        MessageChannelService channelService,
        ILogger<YoloBroadcastService> logger)
    {
        _channelService = channelService;
        _logger = logger;
    }

    /// <summary>
    /// 新增 WebSocket 客戶端
    /// </summary>
    public void AddClient(WebSocket webSocket)
    {
        lock (_clientsLock)
        {
            _clients.Add(webSocket);
            _logger.LogInformation($"[YOLO] 新客戶端連接，總數: {_clients.Count}");
        }
    }

    /// <summary>
    /// 移除 WebSocket 客戶端
    /// </summary>
    public void RemoveClient(WebSocket webSocket)
    {
        lock (_clientsLock)
        {
            _clients.Remove(webSocket);
            _logger.LogInformation($"[YOLO] 客戶端斷線，總數: {_clients.Count}");
        }
    }

    /// <summary>
    /// 背景服務主要執行邏輯
    /// </summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("[YOLO] 廣播服務已啟動");

        // ===== Channel 讀取的關鍵程式碼 =====
        // 
        // ReadAllAsync() 會返回一個 IAsyncEnumerable
        // 配合 await foreach 使用，有以下特性：
        // 
        // 1. 當 Channel 有新訊息時 → 立即執行迴圈內的程式碼
        // 2. 當 Channel 沒訊息時 → 自動等待（不浪費 CPU）
        // 3. 不需要 while(true) + Task.Delay 輪詢
        // 
        // 這就是 Channel 比傳統 List 好的原因！
        
        await foreach (var message in _channelService.YoloChannel.Reader.ReadAllAsync(stoppingToken))
        {
            // 執行到這裡表示：Channel 有新的 YOLO 結果了！

            // 檢查是否有客戶端連接
            if (_clients.Count == 0)
            {
                // 沒有客戶端，直接丟棄訊息
                // 這樣可以避免訊息堆積，保證系統即時性
                _logger.LogDebug("[YOLO] 無客戶端連接，訊息已丟棄");
                continue;
            }

            // 將訊息序列化為 JSON
            var json = JsonSerializer.Serialize(message);
            var buffer = Encoding.UTF8.GetBytes(json);

            // 廣播給所有連接的客戶端
            await BroadcastToAllClientsAsync(buffer);
        }
    }

    /// <summary>
    /// 廣播訊息給所有客戶端
    /// </summary>
    private async Task BroadcastToAllClientsAsync(byte[] buffer)
    {
        var disconnectedClients = new List<WebSocket>();

        // 複製一份 clients 列表，避免在迴圈中修改集合
        List<WebSocket> clientsCopy;
        lock (_clientsLock)
        {
            clientsCopy = _clients.ToList();
        }

        foreach (var client in clientsCopy)
        {
            if (client.State != WebSocketState.Open)
            {
                disconnectedClients.Add(client);
                continue;
            }

            try
            {
                await client.SendAsync(
                    new ArraySegment<byte>(buffer),
                    WebSocketMessageType.Text,
                    endOfMessage: true,
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[YOLO] 發送訊息失敗");
                disconnectedClients.Add(client);
            }
        }

        // 清理斷線的客戶端
        if (disconnectedClients.Count > 0)
        {
            lock (_clientsLock)
            {
                foreach (var client in disconnectedClients)
                {
                    _clients.Remove(client);
                }
            }
            _logger.LogInformation($"[YOLO] 已清理 {disconnectedClients.Count} 個斷線客戶端");
        }
        else
        {
            _logger.LogDebug($"[YOLO] 已廣播訊息給 {clientsCopy.Count} 個客戶端");
        }
    }
}
