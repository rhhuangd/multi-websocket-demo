using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Shared.Models;

Console.WriteLine("╔════════════════════════════════════════════════════════════╗");
Console.WriteLine("║   Multi-WebSocket Client                                   ║");
Console.WriteLine("║   同時連接 3 個 WebSocket Endpoints                        ║");
Console.WriteLine("╚════════════════════════════════════════════════════════════╝\n");

// 定義要連接的 3 個 endpoints
var endpoints = new[]
{
    ("ws://localhost:7000/ws/yolo", "YOLO", ConsoleColor.Cyan, typeof(YoloResult)),
    ("ws://localhost:7000/ws/analysis", "DSE", ConsoleColor.Green, typeof(DseResult)),
    ("ws://localhost:7000/ws/alerts", "ALERT", ConsoleColor.Yellow, typeof(AlertMessage))
};

// 同時啟動 3 個連線任務
var tasks = endpoints.Select(endpoint =>
    ConnectAndReceiveAsync(endpoint.Item1, endpoint.Item2, endpoint.Item3, endpoint.Item4)
).ToArray();

// 等待所有連線任務完成
await Task.WhenAll(tasks);

/// <summary>
/// 連接到 WebSocket 並接收訊息
/// </summary>
static async Task ConnectAndReceiveAsync(string uri, string name, ConsoleColor color, Type messageType)
{
    var client = new ClientWebSocket();

    try
    {
        Console.WriteLine($"[{name}] 連接中...");
        await client.ConnectAsync(new Uri(uri), CancellationToken.None);

        Console.ForegroundColor = color;
        Console.WriteLine($"[{name}] ✓ 已連接到 {uri}\n");
        Console.ResetColor();

        var buffer = new byte[1024 * 16]; // 16KB buffer

        while (client.State == WebSocketState.Open)
        {
            var result = await client.ReceiveAsync(
                new ArraySegment<byte>(buffer),
                CancellationToken.None);

            if (result.MessageType == WebSocketMessageType.Text)
            {
                var json = Encoding.UTF8.GetString(buffer, 0, result.Count);

                // 根據不同的訊息類型解析
                if (messageType == typeof(YoloResult))
                {
                    var yolo = JsonSerializer.Deserialize<YoloResult>(json);
                    if (yolo != null)
                    {
                        Console.ForegroundColor = color;
                        Console.WriteLine($"[{name}] {yolo.Timestamp:HH:mm:ss} | {yolo.CameraId} | " +
                            $"偵測到 {yolo.DetectedObjects.Count} 個物件 | {yolo.InferenceTimeMs}ms");
                        
                        foreach (var obj in yolo.DetectedObjects.Take(3)) // 只顯示前 3 個
                        {
                            Console.WriteLine($"       └─ {obj.Class} ({obj.Confidence:P1}) at ({obj.BoundingBox.X}, {obj.BoundingBox.Y})");
                        }
                        Console.ResetColor();
                    }
                }
                else if (messageType == typeof(DseResult))
                {
                    var dse = JsonSerializer.Deserialize<DseResult>(json);
                    if (dse != null)
                    {
                        Console.ForegroundColor = color;
                        Console.WriteLine($"[{name}] {dse.Timestamp:HH:mm:ss} | {dse.CameraId} | " +
                            $"{dse.AnalysisType} | 人數:{dse.Data.PersonCount} 車輛:{dse.Data.VehicleCount}");
                        
                        if (dse.Data.AnomalyDetected.Any())
                        {
                            Console.ForegroundColor = ConsoleColor.Red;
                            Console.WriteLine($"       ⚠ 異常: {string.Join(", ", dse.Data.AnomalyDetected)}");
                        }
                        Console.ResetColor();
                    }
                }
                else if (messageType == typeof(AlertMessage))
                {
                    var alert = JsonSerializer.Deserialize<AlertMessage>(json);
                    if (alert != null)
                    {
                        var levelColor = alert.Level switch
                        {
                            AlertLevel.Info => ConsoleColor.White,
                            AlertLevel.Warning => ConsoleColor.Yellow,
                            AlertLevel.Critical => ConsoleColor.Red,
                            _ => ConsoleColor.White
                        };

                        Console.ForegroundColor = levelColor;
                        Console.WriteLine($"[{name}] [{alert.Level}] {alert.Timestamp:HH:mm:ss} | " +
                            $"{alert.Source} | {alert.AlertType}");
                        Console.WriteLine($"       └─ {alert.Message}");
                        Console.ResetColor();
                    }
                }
            }
            else if (result.MessageType == WebSocketMessageType.Close)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[{name}] 伺服器關閉連線");
                Console.ResetColor();
                
                await client.CloseAsync(
                    WebSocketCloseStatus.NormalClosure,
                    "Closing",
                    CancellationToken.None);
            }
        }
    }
    catch (Exception ex)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"[{name}] 錯誤: {ex.Message}");
        Console.ResetColor();
    }
    finally
    {
        client.Dispose();
    }
}
