using System.Net.Http.Json;
using Shared.Models;

Console.WriteLine("╔══════════════════════════════════════════════════════════╗");
Console.WriteLine("║   Message Queue Simulator (模擬 RabbitMQ)                ║");
Console.WriteLine("║   產生模擬的 AI 推論結果並發送到 WebSocket Server        ║");
Console.WriteLine("╚══════════════════════════════════════════════════════════╝\n");

Console.WriteLine("等待 WebSocket Server 啟動...");
await Task.Delay(2000);

var httpClient = new HttpClient { BaseAddress = new Uri("http://localhost:7000") };

// 啟動三個生產者，模擬不同的訊息來源
var yoloProducer = Task.Run(() => ProduceYoloResultsAsync(httpClient));
var dseProducer = Task.Run(() => ProduceDseResultsAsync(httpClient));
var alertProducer = Task.Run(() => ProduceAlertsAsync(httpClient));

Console.WriteLine("✓ 所有生產者已啟動");
Console.WriteLine("─────────────────────────────────────────────────────────\n");

await Task.WhenAll(yoloProducer, dseProducer, alertProducer);

// =====================================================
// YOLO 結果生產者 - 每 2 秒產生一筆偵測結果
// =====================================================
static async Task ProduceYoloResultsAsync(HttpClient client)
{
    var random = new Random();
    var objectClasses = new[] { "person", "car", "bicycle", "dog", "cat", "truck" };
    var cameraIds = new[] { "CAM-001", "CAM-002", "CAM-003" };

    while (true)
    {
        try
        {
            var result = new YoloResult
            {
                Timestamp = DateTime.Now,
                CameraId = cameraIds[random.Next(cameraIds.Length)],
                InferenceTimeMs = random.Next(50, 200),
                DetectedObjects = Enumerable.Range(0, random.Next(1, 5))
                    .Select(_ => new DetectedObject
                    {
                        Class = objectClasses[random.Next(objectClasses.Length)],
                        Confidence = (float)(0.7 + random.NextDouble() * 0.3),
                        BoundingBox = new BoundingBox
                        {
                            X = random.Next(0, 1920),
                            Y = random.Next(0, 1080),
                            Width = random.Next(50, 300),
                            Height = random.Next(50, 300)
                        }
                    }).ToList()
            };

            // 發送到 WebSocket Server 的內部 API（Server 會寫入 Channel）
            var response = await client.PostAsJsonAsync("/api/yolo", result);
            
            if (response.IsSuccessStatusCode)
            {
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine($"[YOLO] 已產生偵測結果: {result.CameraId} - 偵測到 {result.DetectedObjects.Count} 個物件");
                Console.ResetColor();
            }

            await Task.Delay(2000); // 每 2 秒
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"[YOLO] 錯誤: {ex.Message}");
            Console.ResetColor();
            await Task.Delay(5000);
        }
    }
}

// =====================================================
// DSE 分析結果生產者 - 每 3 秒產生一筆分析結果
// =====================================================
static async Task ProduceDseResultsAsync(HttpClient client)
{
    var random = new Random();
    var analysisTypes = new[] { "人流統計", "行為分析", "異常偵測", "車流分析" };
    var cameraIds = new[] { "CAM-001", "CAM-002", "CAM-003" };
    var anomalies = new[] { "人員跌倒", "人員徘徊", "車輛違停", "人群聚集" };

    while (true)
    {
        try
        {
            var hasAnomaly = random.Next(0, 3) == 0; // 1/3 機率有異常

            var result = new DseResult
            {
                Timestamp = DateTime.Now,
                CameraId = cameraIds[random.Next(cameraIds.Length)],
                AnalysisType = analysisTypes[random.Next(analysisTypes.Length)],
                ConfidenceScore = (float)(0.8 + random.NextDouble() * 0.2),
                Data = new AnalysisData
                {
                    PersonCount = random.Next(0, 50),
                    VehicleCount = random.Next(0, 20),
                    AnomalyDetected = hasAnomaly 
                        ? new List<string> { anomalies[random.Next(anomalies.Length)] }
                        : new List<string>(),
                    Metadata = new Dictionary<string, object>
                    {
                        ["area"] = $"Zone-{random.Next(1, 5)}",
                        ["density"] = random.Next(0, 100)
                    }
                }
            };

            var response = await client.PostAsJsonAsync("/api/dse", result);
            
            if (response.IsSuccessStatusCode)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine($"[DSE] 已產生分析結果: {result.CameraId} - {result.AnalysisType} " +
                    $"(人數: {result.Data.PersonCount}, 車輛: {result.Data.VehicleCount})");
                Console.ResetColor();
            }

            await Task.Delay(3000); // 每 3 秒
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"[DSE] 錯誤: {ex.Message}");
            Console.ResetColor();
            await Task.Delay(5000);
        }
    }
}

// =====================================================
// 告警訊息生產者 - 每 5 秒產生一筆告警
// =====================================================
static async Task ProduceAlertsAsync(HttpClient client)
{
    var random = new Random();
    var alertTypes = new[] { "入侵偵測", "火災警報", "異常行為", "設備故障" };
    var sources = new[] { "CAM-001", "CAM-002", "SENSOR-01", "SYSTEM" };

    while (true)
    {
        try
        {
            var level = (AlertLevel)random.Next(0, 3);
            var alertType = alertTypes[random.Next(alertTypes.Length)];

            var alert = new AlertMessage
            {
                Timestamp = DateTime.Now,
                Level = level,
                Source = sources[random.Next(sources.Length)],
                AlertType = alertType,
                Message = $"{alertType}警告：偵測到異常狀況",
                AdditionalInfo = new Dictionary<string, object>
                {
                    ["severity"] = level.ToString(),
                    ["requiresAction"] = level == AlertLevel.Critical
                }
            };

            var response = await client.PostAsJsonAsync("/api/alert", alert);
            
            if (response.IsSuccessStatusCode)
            {
                var color = level switch
                {
                    AlertLevel.Info => ConsoleColor.White,
                    AlertLevel.Warning => ConsoleColor.Yellow,
                    AlertLevel.Critical => ConsoleColor.Red,
                    _ => ConsoleColor.White
                };

                Console.ForegroundColor = color;
                Console.WriteLine($"[ALERT] [{level}] {alert.Source} - {alert.AlertType}");
                Console.ResetColor();
            }

            await Task.Delay(5000); // 每 5 秒
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"[ALERT] 錯誤: {ex.Message}");
            Console.ResetColor();
            await Task.Delay(5000);
        }
    }
}
