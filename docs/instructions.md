# Multi-WebSocket Demo with Message Queue Integration

## 專案簡介

這是一個整合 **Message Queue** 和 **WebSocket** 的完整示範專案，模擬從 RabbitMQ 接收 AI 推論結果（YOLO 物件偵測、DSE 分析）並即時推送給 WebSocket 客戶端。

## 🏗️ 系統架構

```
┌──────────────────────────────────────────────────────────┐
│ Message Queue Simulator (模擬 RabbitMQ)                  │
│  • YoloResultProducer    - 每 2 秒產生 YOLO 偵測結果      │
│  • DseAnalysisProducer   - 每 3 秒產生 DSE 分析結果       │
│  • AlertProducer         - 每 5 秒產生告警訊息            │
└─────────────┬────────────────────────────────────────────┘
              │ (模擬 MQ 訊息)
              ↓
┌──────────────────────────────────────────────────────────┐
│ Message Channels (記憶體緩衝 - 使用 System.Threading.Channels) │
│  • Channel<YoloResult>       - YOLO 偵測結果佇列          │
│  • Channel<DseResult>        - DSE 分析結果佇列           │
│  • Channel<AlertMessage>     - 告警訊息佇列               │
└─────────────┬────────────────────────────────────────────┘
              │ (事件驅動，零 CPU 浪費)
              ↓
┌──────────────────────────────────────────────────────────┐
│ WebSocket Server (單一 Server，多個 Endpoints)            │
│  • /ws/yolo      - YOLO 偵測結果推送                      │
│  • /ws/analysis  - DSE 分析結果推送                       │
│  • /ws/alerts    - 告警訊息推送                           │
└─────────────┬────────────────────────────────────────────┘
              ↓
┌──────────────────────────────────────────────────────────┐
│ WebSocket Clients                                         │
│  • 同時連接 3 個 endpoints 接收即時訊息                    │
└──────────────────────────────────────────────────────────┘
```

## 📦 專案結構

```
multi-websocket-demo/
├── .github/
│   └── instructions.md          # 本檔案
├── Shared/
│   ├── Models/                  # 共用的資料模型
│   │   ├── YoloResult.cs
│   │   ├── DseResult.cs
│   │   └── AlertMessage.cs
│   └── Services/                # 共用服務
│       └── IMessageChannel.cs
├── MessageQueueSimulator/       # 模擬 RabbitMQ 的訊息生產者
│   ├── Program.cs
│   └── Producers/
│       ├── YoloResultProducer.cs
│       ├── DseAnalysisProducer.cs
│       └── AlertProducer.cs
├── WebSocketServer/             # WebSocket 伺服器
│   ├── Program.cs
│   ├── Services/
│   │   ├── MessageChannelService.cs      # Channel 管理服務
│   │   ├── YoloBroadcastService.cs       # YOLO 訊息廣播
│   │   ├── DseBroadcastService.cs        # DSE 訊息廣播
│   │   └── AlertBroadcastService.cs      # Alert 訊息廣播
│   └── Handlers/
│       ├── YoloWebSocketHandler.cs
│       ├── DseWebSocketHandler.cs
│       └── AlertWebSocketHandler.cs
├── WebSocketClient/             # WebSocket 客戶端
│   └── Program.cs
└── MultiWebSocketDemo.sln
```

## 🔑 核心技術：System.Threading.Channels

### 什麼是 Channel？

**Channel** 是 .NET 提供的**生產者-消費者模式**實作，用於**線程安全**的訊息傳遞。

### 為什麼使用 Channel 而不是 List？

| 特性 | List + While Loop | Channel (本專案使用) |
|------|------------------|---------------------|
| **CPU 使用** | 高（持續輪詢） | 極低（事件驅動） |
| **延遲** | 100-500ms | <1ms（即時觸發） |
| **線程安全** | 需手動加鎖 (lock) | 內建保證 |
| **背壓控制** | 需自己實作 | 內建支援 |
| **訊息堆積** | 可能無限增長 | 可設定上限 |

### Channel 基本概念

```csharp
// 建立一個可容納 1000 筆訊息的 Channel
var channel = Channel.CreateBounded<YoloResult>(new BoundedChannelOptions(1000)
{
    FullMode = BoundedChannelFullMode.DropOldest // 滿了就丟棄最舊的訊息
});

// 生產者：寫入訊息（不會阻塞）
await channel.Writer.WriteAsync(yoloResult);

// 消費者：讀取訊息（沒有訊息時會自動等待，不浪費 CPU）
await foreach (var message in channel.Reader.ReadAllAsync())
{
    // 處理訊息...
}
```

### Channel 的兩種模式

#### 1. Unbounded Channel (無限制)
```csharp
var channel = Channel.CreateUnbounded<YoloResult>();
```
- ✅ 永不阻塞生產者
- ⚠️ 記憶體可能無限增長

#### 2. Bounded Channel (有限制) - **本專案採用**
```csharp
var channel = Channel.CreateBounded<YoloResult>(new BoundedChannelOptions(1000)
{
    FullMode = BoundedChannelFullMode.DropOldest
});
```
- ✅ 記憶體可控
- ✅ 自動丟棄舊訊息（適合即時性需求）
- 其他選項：
  - `DropWrite` - 丟棄新訊息
  - `Wait` - 阻塞生產者直到有空間

## 🚀 執行步驟

### 1. 啟動 WebSocket Server
```bash
cd WebSocketServer
dotnet run
```
Server 將在 `http://localhost:7000` 啟動

### 2. 啟動 Message Queue Simulator（模擬 RabbitMQ）
```bash
cd MessageQueueSimulator
dotnet run
```
開始產生模擬的 AI 推論結果並發送到 Channel

### 3. 啟動 WebSocket Client
```bash
cd WebSocketClient
dotnet run
```
同時連接 3 個 endpoints 並接收即時訊息

## 📊 訊息流程說明

### 流程 1: YOLO 物件偵測結果
```
[YoloResultProducer] 
    → 每 2 秒產生偵測結果
    → 寫入 Channel<YoloResult>
    → YoloBroadcastService 自動觸發
    → 推送給所有連接 /ws/yolo 的 clients
```

### 流程 2: DSE 分析結果
```
[DseAnalysisProducer] 
    → 每 3 秒產生分析結果
    → 寫入 Channel<DseResult>
    → DseBroadcastService 自動觸發
    → 推送給所有連接 /ws/analysis 的 clients
```

### 流程 3: 告警訊息
```
[AlertProducer] 
    → 每 5 秒產生告警訊息
    → 寫入 Channel<AlertMessage>
    → AlertBroadcastService 自動觸發
    → 推送給所有連接 /ws/alerts 的 clients
```

## 🎯 關鍵設計決策

### 1. 沒有 Client 時的處理

**策略：仍然消費訊息但不發送** ✅

```csharp
await foreach (var message in _channel.Reader.ReadAllAsync())
{
    if (_clients.Count == 0)
    {
        // 沒有客戶端連接，直接丟棄訊息
        // 這樣可以避免訊息堆積
        _logger.LogDebug("No clients connected, message discarded");
        continue;
    }
    
    // 有客戶端才廣播
    await BroadcastToAllClients(message);
}
```

**為什麼這樣做？**
- ✅ 避免 Message Queue 訊息堆積
- ✅ 保證系統即時性
- ✅ 新 client 連接時不會收到過時訊息

### 2. 背壓處理

當訊息產生速度 > WebSocket 發送速度時：

```csharp
// 使用 Bounded Channel + DropOldest
FullMode = BoundedChannelFullMode.DropOldest
```

- 自動丟棄最舊的訊息
- 保證接收到的都是最新資料（適合即時監控場景）

### 3. 錯誤處理

#### RabbitMQ 斷線（本專案為模擬器，實際專案需處理）
```csharp
try
{
    await ProduceMessages();
}
catch (Exception ex)
{
    _logger.LogError(ex, "Producer error, retrying...");
    await Task.Delay(5000);
}
```

#### WebSocket 發送失敗
```csharp
try
{
    await client.SendAsync(message);
}
catch
{
    // 標記為斷線，稍後清理
    disconnectedClients.Add(client);
}
```

## 🔧 實際應用場景

### 替換成真實的 RabbitMQ

本專案使用 `MessageQueueSimulator` 模擬，實際應用時替換為：

```csharp
// 安裝 NuGet: RabbitMQ.Client

public class RabbitMQYoloConsumer : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { HostName = "localhost" };
        using var connection = factory.CreateConnection();
        using var channel = connection.CreateModel();
        
        channel.QueueDeclare(queue: "yolo.results", durable: true, ...);
        
        var consumer = new EventingBasicConsumer(channel);
        consumer.Received += async (model, ea) =>
        {
            var body = ea.Body.ToArray();
            var json = Encoding.UTF8.GetString(body);
            var result = JsonSerializer.Deserialize<YoloResult>(json);
            
            // 寫入 Channel (取代 List)
            await _messageChannel.Writer.WriteAsync(result);
            
            channel.BasicAck(ea.DeliveryTag, false);
        };
        
        channel.BasicConsume(queue: "yolo.results", autoAck: false, consumer: consumer);
        
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}
```

## 📈 監控指標

建議追蹤以下指標：

1. **Channel 緩衝區大小**
   ```csharp
   var count = _channel.Reader.Count; // 當前待處理訊息數
   ```

2. **訊息處理速度**
   - 每秒接收訊息數
   - 每秒發送訊息數

3. **WebSocket 連線數**
   - 各 endpoint 的連線數

4. **訊息丟失率**
   - Bounded Channel DropOldest 時的丟棄數量

## 🎓 學習重點

### Channel 相關
1. **Producer-Consumer Pattern** - 生產者消費者模式
2. **Async Enumeration** - `await foreach` 的使用
3. **Bounded vs Unbounded** - 有界與無界佇列
4. **Backpressure** - 背壓控制

### WebSocket 相關
1. **Multi-Endpoint Architecture** - 多端點架構
2. **Broadcast Pattern** - 廣播模式
3. **Connection Management** - 連線管理

### 整合相關
1. **Hosted Services** - 背景服務
2. **Dependency Injection** - 依賴注入
3. **Graceful Shutdown** - 優雅關閉

## 🚨 注意事項

1. **Channel 容量設定**
   - 根據訊息產生速度調整
   - 本專案設為 1000 筆

2. **訊息序列化**
   - 使用 `System.Text.Json`
   - 確保 Client/Server 模型一致

3. **錯誤處理**
   - Producer 失敗不影響 Server
   - WebSocket 斷線自動清理

4. **記憶體管理**
   - Bounded Channel 防止記憶體洩漏
   - 定期清理斷線的 clients

## 🔗 相關資源

- [System.Threading.Channels 官方文件](https://docs.microsoft.com/en-us/dotnet/api/system.threading.channels)
- [WebSocket in ASP.NET Core](https://docs.microsoft.com/en-us/aspnet/core/fundamentals/websockets)
- [Background tasks with Hosted Services](https://docs.microsoft.com/en-us/aspnet/core/fundamentals/host/hosted-services)

## 🎉 總結

本專案展示了如何使用 **Channel** 替代傳統的 **List + While Loop**，實現：
- ✅ 零 CPU 浪費（事件驅動）
- ✅ 低延遲（<1ms）
- ✅ 線程安全（無需手動加鎖）
- ✅ 記憶體可控（Bounded Channel）
- ✅ 即使無 client 也持續消費訊息（避免堆積）

這是實作 **Message Queue + WebSocket 整合** 的最佳實踐！
