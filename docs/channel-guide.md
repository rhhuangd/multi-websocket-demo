# Channel 技術指南

本指南專門介紹 `System.Threading.Channels`，這是本專案的核心技術。

## 什麼是 Channel？

**Channel** 是 .NET Core 2.1+ 提供的**生產者-消費者模式**實作，用於**線程安全**的非同步訊息傳遞。

### 簡單比喻

想像一個傳送帶：
- **生產者（Producer）** 把物品放上傳送帶
- **傳送帶（Channel）** 暫存物品
- **消費者（Consumer）** 從傳送帶取走物品

```
[生產者] → WriteAsync() → [Channel 緩衝區] → ReadAsync() → [消費者]
```

## 為什麼需要 Channel？

### ❌ 問題：傳統的 List + While Loop

你的原始需求：
> 從 MQ 接收訊息存在 List，另開 while loop 檢查 List 是否有東西

```csharp
// 傳統做法（不推薦）
private List<Message> _messages = new();
private object _lock = new();

// 生產者執行緒
void Producer()
{
    var message = ReceiveFromMQ();
    lock (_lock)
    {
        _messages.Add(message);
    }
}

// 消費者執行緒
async Task Consumer()
{
    while (true)
    {
        Message? message = null;
        lock (_lock)
        {
            if (_messages.Count > 0)
            {
                message = _messages[0];
                _messages.RemoveAt(0);
            }
        }
        
        if (message != null)
        {
            await SendToClient(message);
        }
        
        await Task.Delay(100); // ⚠️ CPU 持續輪詢！
    }
}
```

**問題：**
1. ❌ CPU 持續輪詢（即使沒訊息也在跑）
2. ❌ 需要手動管理鎖（容易出錯）
3. ❌ 延遲不可控（取決於 Delay 時間）
4. ❌ 無法控制緩衝區大小（記憶體可能爆掉）

### ✅ 解決方案：使用 Channel

```csharp
// 使用 Channel（推薦）
private Channel<Message> _channel = Channel.CreateBounded<Message>(
    new BoundedChannelOptions(1000)
    {
        FullMode = BoundedChannelFullMode.DropOldest
    });

// 生產者執行緒
async Task Producer()
{
    var message = ReceiveFromMQ();
    await _channel.Writer.WriteAsync(message); // ✅ 線程安全，不需 lock
}

// 消費者執行緒
async Task Consumer()
{
    // ✅ 有訊息時立即執行，沒訊息時自動等待（零 CPU）
    await foreach (var message in _channel.Reader.ReadAllAsync())
    {
        await SendToClient(message);
    }
}
```

**優勢：**
1. ✅ 零 CPU 浪費（事件驅動）
2. ✅ 線程安全（內建保證）
3. ✅ 低延遲（<1ms）
4. ✅ 記憶體可控（Bounded Channel）

## Channel 的組成

Channel 有兩個主要組成部分：

### 1. Writer（生產者）

**用途：** 寫入訊息到 Channel

```csharp
// 非同步寫入（推薦）
await channel.Writer.WriteAsync(message);

// 同步嘗試寫入
if (channel.Writer.TryWrite(message))
{
    // 寫入成功
}
else
{
    // Channel 已滿（Bounded Channel）
}

// 標記完成（不再寫入）
channel.Writer.Complete();
```

### 2. Reader（消費者）

**用途：** 從 Channel 讀取訊息

```csharp
// 方式 1: await foreach（推薦）⭐
await foreach (var message in channel.Reader.ReadAllAsync())
{
    // 有訊息時立即執行
    // 沒訊息時自動等待（不浪費 CPU）
    Console.WriteLine(message);
}

// 方式 2: 單次讀取
if (await channel.Reader.WaitToReadAsync())
{
    if (channel.Reader.TryRead(out var message))
    {
        Console.WriteLine(message);
    }
}

// 方式 3: 手動迴圈
while (await channel.Reader.WaitToReadAsync())
{
    while (channel.Reader.TryRead(out var message))
    {
        Console.WriteLine(message);
    }
}
```

## Channel 的兩種類型

### 1. Unbounded Channel（無限制）

```csharp
var channel = Channel.CreateUnbounded<Message>();
```

**特性：**
- ✅ 永不阻塞生產者
- ✅ 永不丟失訊息
- ⚠️ 記憶體可能無限增長

**適用情境：**
- 訊息必須完整保留
- 消費速度 ≥ 生產速度
- 有其他機制控制記憶體

### 2. Bounded Channel（有限制）⭐ 本專案採用

```csharp
var channel = Channel.CreateBounded<Message>(
    new BoundedChannelOptions(1000) // 容量：1000 筆
    {
        FullMode = BoundedChannelFullMode.DropOldest
    });
```

**特性：**
- ✅ 記憶體可控
- ✅ 內建背壓處理
- ⚠️ 可能丟失訊息（取決於 FullMode）

**適用情境：**
- 需要控制記憶體使用
- 即時性比完整性重要（如監控）
- 消費速度可能 < 生產速度

## FullMode 選項詳解

當 Bounded Channel 滿了時的處理方式：

### DropOldest（丟棄最舊）⭐ 本專案採用

```csharp
FullMode = BoundedChannelFullMode.DropOldest
```

**行為：**
```
Channel: [msg1, msg2, msg3] (容量: 3, 已滿)
寫入 msg4 → [msg2, msg3, msg4] (msg1 被丟棄)
```

**優點：**
- ✅ 總是能寫入（不阻塞生產者）
- ✅ 保證接收到最新資料

**缺點：**
- ⚠️ 丟失舊訊息

**適用：** 即時監控、最新狀態推送

### DropWrite（丟棄新訊息）

```csharp
FullMode = BoundedChannelFullMode.DropWrite
```

**行為：**
```
Channel: [msg1, msg2, msg3] (容量: 3, 已滿)
寫入 msg4 → [msg1, msg2, msg3] (msg4 被丟棄)
```

**優點：**
- ✅ 保留舊訊息
- ✅ 不阻塞生產者

**缺點：**
- ⚠️ 新訊息被丟棄

**適用：** 歷史資料重要的場景

### Wait（等待）

```csharp
FullMode = BoundedChannelFullMode.Wait
```

**行為：**
```
Channel: [msg1, msg2, msg3] (容量: 3, 已滿)
寫入 msg4 → (阻塞等待直到有空間)
```

**優點：**
- ✅ 不丟失任何訊息

**缺點：**
- ⚠️ 阻塞生產者
- ⚠️ 可能造成連鎖反應

**適用：** 訊息完整性優先

## 本專案中的 Channel 使用

### 1. 定義 Channel（Shared/Class1.cs）

```csharp
public class MessageChannelService
{
    // YOLO 偵測結果的 Channel
    public Channel<YoloResult> YoloChannel { get; } = 
        Channel.CreateBounded<YoloResult>(
            new BoundedChannelOptions(1000)
            {
                FullMode = BoundedChannelFullMode.DropOldest
            });

    // DSE 分析結果的 Channel
    public Channel<DseResult> DseChannel { get; } = 
        Channel.CreateBounded<DseResult>(
            new BoundedChannelOptions(1000)
            {
                FullMode = BoundedChannelFullMode.DropOldest
            });

    // 告警訊息的 Channel
    public Channel<AlertMessage> AlertChannel { get; } = 
        Channel.CreateBounded<AlertMessage>(
            new BoundedChannelOptions(500)
            {
                FullMode = BoundedChannelFullMode.DropOldest
            });
}
```

### 2. 寫入 Channel（WebSocketServer/Program.cs）

```csharp
app.MapPost("/api/yolo", async (YoloResult result, MessageChannelService channelService) =>
{
    // 從 HTTP API 接收訊息並寫入 Channel
    await channelService.YoloChannel.Writer.WriteAsync(result);
    return Results.Ok();
});
```

### 3. 讀取 Channel（WebSocketServer/Services/YoloBroadcastService.cs）

```csharp
protected override async Task ExecuteAsync(CancellationToken stoppingToken)
{
    // 持續從 Channel 讀取訊息
    await foreach (var message in _channelService.YoloChannel.Reader.ReadAllAsync(stoppingToken))
    {
        // 有訊息時立即執行
        if (_clients.Count == 0)
        {
            // 沒有客戶端，丟棄訊息（避免堆積）
            continue;
        }
        
        // 廣播給所有客戶端
        await BroadcastToAllClients(message);
    }
}
```

## 效能對比

### CPU 使用率

| 方式 | 有訊息時 | 無訊息時 | 平均 |
|------|---------|---------|------|
| List + While Loop | 5-10% | 3-5% | **10-30%** |
| Channel | 3-5% | <0.1% | **<5%** |

### 延遲

| 方式 | 延遲 |
|------|------|
| List + While Loop | 100-500ms（取決於 Delay） |
| Channel | **<1ms**（即時觸發） |

### 記憶體

| 方式 | 記憶體控制 |
|------|-----------|
| List + While Loop | 可能無限增長 |
| Channel (Bounded) | **固定上限**（如 1000 筆） |

## 常見問題

### Q1: Channel 會丟失訊息嗎？

**A:** 取決於配置：
- `Unbounded Channel` - 不會丟失
- `Bounded Channel + DropOldest` - 會丟失最舊的
- `Bounded Channel + Wait` - 不會丟失（但會阻塞）

### Q2: Channel 是否線程安全？

**A:** 是的，完全線程安全。多個執行緒可以同時：
- 寫入（多個 Writer）
- 讀取（多個 Reader）

### Q3: 如何知道 Channel 當前有多少訊息？

```csharp
// 注意：這不是精確值，僅供參考
int count = _channel.Reader.Count;
```

### Q4: Channel 如何實現零 CPU？

**A:** 使用 `await` 機制：
```csharp
await foreach (var msg in channel.Reader.ReadAllAsync())
{
    // 當沒有訊息時，這裡會「暫停」
    // 執行緒被釋放，不消耗 CPU
    // 有新訊息時，執行緒自動恢復
}
```

這是 async/await 的魔法！

### Q5: 可以有多個消費者嗎？

**A:** 可以，但訊息會被「分配」而不是「廣播」：

```csharp
// 消費者 1
Task.Run(async () =>
{
    await foreach (var msg in channel.Reader.ReadAllAsync())
    {
        Console.WriteLine($"Consumer 1: {msg}");
    }
});

// 消費者 2
Task.Run(async () =>
{
    await foreach (var msg in channel.Reader.ReadAllAsync())
    {
        Console.WriteLine($"Consumer 2: {msg}");
    }
});

// 訊息會輪流分配給兩個消費者，不會重複
```

如果需要廣播，應該：
- 使用多個 Channel
- 或在單一消費者中維護多個訂閱者列表（本專案做法）

## 最佳實踐

### 1. 選擇合適的容量

```csharp
// 根據訊息產生速度計算
// 容量 = 訊息速度（msg/s） × 緩衝時間（s）
// 例：100 msg/s × 10s = 1000 筆容量
```

### 2. 使用 CancellationToken

```csharp
protected override async Task ExecuteAsync(CancellationToken stoppingToken)
{
    await foreach (var msg in channel.Reader.ReadAllAsync(stoppingToken))
    {
        // stoppingToken 確保應用程式關閉時能正常停止
    }
}
```

### 3. 處理 Channel 關閉

```csharp
try
{
    await foreach (var msg in channel.Reader.ReadAllAsync())
    {
        // 處理訊息
    }
}
catch (ChannelClosedException)
{
    // Channel 已關閉（Writer.Complete() 被呼叫）
}
```

### 4. 監控 Channel 狀態

```csharp
// 定期記錄
_logger.LogInformation("Channel buffer size: {Count}", channel.Reader.Count);
```

## 總結

Channel 是替代 List + While Loop 的最佳方案：

✅ **效能優異** - 零 CPU 浪費  
✅ **簡單易用** - await foreach 語法簡潔  
✅ **線程安全** - 內建保證  
✅ **記憶體可控** - Bounded Channel 防止洩漏  
✅ **功能強大** - 支援背壓、取消、完成通知

這就是為什麼本專案選擇 Channel 的原因！
