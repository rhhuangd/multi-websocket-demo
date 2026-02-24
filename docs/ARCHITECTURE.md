# Multi-WebSocket Demo 架構說明

## 系統架構概覽

本專案展示如何使用 **System.Threading.Channels** 整合 Message Queue 和 WebSocket，實現高效能的即時訊息推送系統。

## 架構圖

```
┌─────────────────────────────────────────────────────┐
│ MessageQueueSimulator (模擬 RabbitMQ)               │
│  • YoloResultProducer    - 每 2 秒產生偵測結果      │
│  • DseAnalysisProducer   - 每 3 秒產生分析結果      │
│  • AlertProducer         - 每 5 秒產生告警訊息      │
└───────────────┬─────────────────────────────────────┘
                │ HTTP POST (/api/yolo, /api/dse, /api/alert)
                ↓
┌─────────────────────────────────────────────────────┐
│ WebSocketServer - HTTP API Layer                    │
│  • POST /api/yolo   → 接收 YOLO 結果                │
│  • POST /api/dse    → 接收 DSE 結果                 │
│  • POST /api/alert  → 接收告警訊息                  │
└───────────────┬─────────────────────────────────────┘
                │ channel.Writer.WriteAsync(message)
                ↓
┌─────────────────────────────────────────────────────┐
│ Channel<T> - 記憶體緩衝層 ⭐ 核心組件                │
│  • Channel<YoloResult>    (容量: 1000)              │
│  • Channel<DseResult>     (容量: 1000)              │
│  • Channel<AlertMessage>  (容量: 500)               │
│                                                      │
│  特性：                                              │
│  ✅ 事件驅動（零 CPU 浪費）                          │
│  ✅ 線程安全（內建保證）                             │
│  ✅ 背壓控制（DropOldest）                          │
└───────────────┬─────────────────────────────────────┘
                │ await foreach (var msg in channel.Reader...)
                ↓
┌─────────────────────────────────────────────────────┐
│ Broadcast Services (BackgroundService)              │
│  • YoloBroadcastService   - YOLO 訊息廣播服務       │
│  • DseBroadcastService    - DSE 訊息廣播服務        │
│  • AlertBroadcastService  - 告警訊息廣播服務        │
│                                                      │
│  職責：                                              │
│  1. 從 Channel 讀取訊息                             │
│  2. 廣播給所有連接的 WebSocket 客戶端               │
│  3. 自動清理斷線的客戶端                            │
└───────────────┬─────────────────────────────────────┘
                │ webSocket.SendAsync(jsonMessage)
                ↓
┌─────────────────────────────────────────────────────┐
│ WebSocket Endpoints                                  │
│  • /ws/yolo      - YOLO 偵測結果推送                │
│  • /ws/analysis  - DSE 分析結果推送                 │
│  • /ws/alerts    - 告警訊息推送                     │
└───────────────┬─────────────────────────────────────┘
                │ WebSocket Protocol
                ↓
┌─────────────────────────────────────────────────────┐
│ WebSocketClient                                      │
│  • 同時連接 3 個 endpoints                          │
│  • 接收並顯示即時訊息                               │
└─────────────────────────────────────────────────────┘
```

## 核心組件說明

### 1. MessageQueueSimulator

**用途：** 模擬 RabbitMQ，產生測試用的 AI 推論結果

**組成：**
- `YoloResultProducer` - 產生物件偵測結果
- `DseAnalysisProducer` - 產生行為分析結果
- `AlertProducer` - 產生告警訊息

**實際應用：** 可替換為真實的 RabbitMQ Consumer

### 2. MessageChannelService ⭐

**用途：** 管理所有訊息通道，是 Channel 架構的核心

**特性：**
```csharp
// Bounded Channel - 有界通道
Channel.CreateBounded<T>(new BoundedChannelOptions(1000)
{
    FullMode = BoundedChannelFullMode.DropOldest
});
```

**為什麼使用 Channel？**

| 需求 | 傳統 List + While Loop | Channel |
|------|----------------------|---------|
| 生產者寫入 | list.Add() + lock | channel.Writer.WriteAsync() |
| 消費者讀取 | while + if + Delay | await foreach |
| CPU 使用 | 持續輪詢 (10-30%) | 事件驅動 (<5%) |
| 延遲 | 100-500ms | <1ms |
| 線程安全 | 手動 lock | 內建保證 |
| 背壓控制 | 需自己實作 | 內建 DropOldest |

### 3. Broadcast Services

**用途：** 背景服務，持續從 Channel 讀取訊息並廣播

**關鍵程式碼：**
```csharp
protected override async Task ExecuteAsync(CancellationToken stoppingToken)
{
    // 事件驅動：有訊息時自動觸發，沒訊息時自動等待
    await foreach (var message in _channel.Reader.ReadAllAsync(stoppingToken))
    {
        if (_clients.Count == 0)
        {
            // 即使無客戶端也持續消費，避免訊息堆積
            continue;
        }
        
        await BroadcastToAllClients(message);
    }
}
```

**設計決策：**
- ✅ 即使無客戶端也持續消費訊息
- ✅ 自動清理斷線的客戶端
- ✅ 錯誤隔離（單一客戶端失敗不影響其他）

### 4. WebSocket Handlers

**用途：** 處理 WebSocket 連線生命週期

**職責：**
- 接受 WebSocket 連線
- 將客戶端註冊到對應的 Broadcast Service
- 維持連線直到客戶端斷線
- 斷線時自動清理

## 訊息流程詳解

### 流程 1: 訊息生產（Producer → Channel）

```
1. MessageQueueSimulator 產生訊息
   ↓
2. HTTP POST 到 WebSocketServer API
   ↓
3. API 接收訊息並寫入 Channel
   await channelService.YoloChannel.Writer.WriteAsync(result);
   ↓
4. Channel 儲存訊息（記憶體緩衝）
```

### 流程 2: 訊息消費（Channel → Client）

```
1. BroadcastService 從 Channel 讀取
   await foreach (var msg in channel.Reader.ReadAllAsync())
   ↓
2. 檢查是否有客戶端連接
   if (_clients.Count == 0) continue;
   ↓
3. 序列化訊息為 JSON
   var json = JsonSerializer.Serialize(message);
   ↓
4. 廣播給所有客戶端
   await webSocket.SendAsync(buffer);
   ↓
5. 客戶端接收並顯示
   Console.WriteLine(message);
```

## 關鍵設計模式

### 1. Producer-Consumer Pattern（生產者-消費者）

**生產者：** MessageQueueSimulator  
**緩衝區：** Channel<T>  
**消費者：** BroadcastService

**優勢：**
- 解耦生產和消費
- 自動處理速度差異
- 內建背壓控制

### 2. Broadcast Pattern（廣播模式）

**實作：** BroadcastService  
**特性：** 一對多訊息推送

### 3. Repository Pattern（倉儲模式）

**實作：** MessageChannelService  
**特性：** 集中管理所有 Channel

## 擴展性設計

### 水平擴展

如果需要多個 Server 實例：

```
[Load Balancer]
    ↓
[Server 1] [Server 2] [Server 3]
    ↓           ↓           ↓
[Redis Pub/Sub] ← 集中式訊息分發
```

### 垂直擴展

調整 Channel 容量：

```csharp
// 高流量情境
Channel.CreateBounded<T>(new BoundedChannelOptions(10000)
{
    FullMode = BoundedChannelFullMode.DropOldest
});
```

## 效能考量

### Channel 容量設定

| 訊息類型 | 預設容量 | 理由 |
|---------|---------|------|
| YoloResult | 1000 | 頻繁產生（每 2 秒） |
| DseResult | 1000 | 中等頻率（每 3 秒） |
| AlertMessage | 500 | 低頻率（每 5 秒） |

### FullMode 選擇

**DropOldest（本專案採用）：**
- ✅ 保證即時性（總是最新資料）
- ✅ 適合監控場景
- ⚠️ 可能丟失歷史訊息

**Wait（替代方案）：**
- ✅ 保證訊息完整性
- ⚠️ 可能阻塞生產者
- 適合需要完整記錄的場景

**DropWrite（替代方案）：**
- ✅ 保留舊訊息
- ⚠️ 新訊息被丟棄
- 適合歷史資料重要的場景

## 錯誤處理策略

### 1. Producer 錯誤

```csharp
try
{
    await ProduceMessages();
}
catch (Exception ex)
{
    _logger.LogError(ex, "Producer error");
    await Task.Delay(5000); // 重試
}
```

### 2. Channel 寫入錯誤

Channel 是記憶體操作，幾乎不會失敗。如果失敗通常是：
- 應用程式關閉（CancellationToken）
- 記憶體不足（極少見）

### 3. WebSocket 發送錯誤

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

## 監控指標

### 建議追蹤的指標

1. **Channel 緩衝區大小**
   - `channel.Reader.Count`
   - 監控是否接近容量上限

2. **訊息處理速度**
   - 每秒接收訊息數
   - 每秒發送訊息數

3. **WebSocket 連線數**
   - 各 endpoint 的連線數
   - 連線/斷線頻率

4. **訊息丟失率**
   - DropOldest 觸發次數

5. **延遲**
   - Producer → Client 端到端延遲

## 總結

本架構的核心優勢：

✅ **高效能** - Channel 事件驅動，CPU 使用率極低  
✅ **可擴展** - 易於添加新的訊息類型和 endpoints  
✅ **可維護** - 關注點分離，程式碼清晰  
✅ **可靠性** - 背壓控制，防止記憶體溢出  
✅ **即時性** - <1ms 延遲，適合即時監控場景

這是實作 Message Queue + WebSocket 整合的最佳實踐！
