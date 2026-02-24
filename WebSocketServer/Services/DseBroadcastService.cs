using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Shared;
using Shared.Models;

namespace WebSocketServer.Services;

/// <summary>
/// DSE 訊息廣播服務
/// </summary>
public class DseBroadcastService : BackgroundService
{
    private readonly MessageChannelService _channelService;
    private readonly ILogger<DseBroadcastService> _logger;
    private readonly List<WebSocket> _clients = new();
    private readonly object _clientsLock = new();

    public DseBroadcastService(
        MessageChannelService channelService,
        ILogger<DseBroadcastService> logger)
    {
        _channelService = channelService;
        _logger = logger;
    }

    public void AddClient(WebSocket webSocket)
    {
        lock (_clientsLock)
        {
            _clients.Add(webSocket);
            _logger.LogInformation($"[DSE] 新客戶端連接，總數: {_clients.Count}");
        }
    }

    public void RemoveClient(WebSocket webSocket)
    {
        lock (_clientsLock)
        {
            _clients.Remove(webSocket);
            _logger.LogInformation($"[DSE] 客戶端斷線，總數: {_clients.Count}");
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("[DSE] 廣播服務已啟動");

        // 從 Channel 讀取 DSE 分析結果
        await foreach (var message in _channelService.DseChannel.Reader.ReadAllAsync(stoppingToken))
        {
            if (_clients.Count == 0)
            {
                _logger.LogDebug("[DSE] 無客戶端連接，訊息已丟棄");
                continue;
            }

            var json = JsonSerializer.Serialize(message);
            var buffer = Encoding.UTF8.GetBytes(json);
            await BroadcastToAllClientsAsync(buffer);
        }
    }

    private async Task BroadcastToAllClientsAsync(byte[] buffer)
    {
        var disconnectedClients = new List<WebSocket>();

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
                _logger.LogWarning(ex, "[DSE] 發送訊息失敗");
                disconnectedClients.Add(client);
            }
        }

        if (disconnectedClients.Count > 0)
        {
            lock (_clientsLock)
            {
                foreach (var client in disconnectedClients)
                {
                    _clients.Remove(client);
                }
            }
            _logger.LogInformation($"[DSE] 已清理 {disconnectedClients.Count} 個斷線客戶端");
        }
        else
        {
            _logger.LogDebug($"[DSE] 已廣播訊息給 {clientsCopy.Count} 個客戶端");
        }
    }
}
