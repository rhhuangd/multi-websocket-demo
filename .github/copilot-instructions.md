# GitHub Copilot Instructions for Multi-WebSocket Demo

This project demonstrates Message Queue + WebSocket integration using **System.Threading.Channels**.

## Project Context

This is an educational demo showing how to replace traditional `List + While Loop` with **Channel** for better performance.

### Core Technologies
- .NET 9.0
- System.Threading.Channels ⭐ (Core component)
- ASP.NET Core WebSocket
- BackgroundService

### Project Structure
```
multi-websocket-demo/
├── Shared/
│   ├── Models/              # YoloResult, DseResult, AlertMessage
│   └── Class1.cs            # MessageChannelService (Channel管理)
├── MessageQueueSimulator/   # 模擬 RabbitMQ (HTTP POST)
├── WebSocketServer/
│   ├── Services/            # YoloBroadcastService, etc. (使用Channel)
│   ├── Handlers/            # WebSocket連線處理
│   └── Program.cs           # HTTP API + WebSocket endpoints
├── WebSocketClient/         # 同時連接3個endpoints
└── docs/                    # 詳細文件
    ├── channel-guide.md     # Channel技術指南
    └── ARCHITECTURE.md      # 架構說明
```

## Key Design Patterns

### 1. Channel Pattern (替代 List + While Loop)

**❌ Don't use (old way):**
```csharp
// CPU持續輪詢，浪費資源
while (true) {
    if (list.Count > 0) {
        var item = list[0];
        list.RemoveAt(0);
        // process...
    }
    await Task.Delay(100);
}
```

**✅ Use Channel (recommended):**
```csharp
// 事件驅動，零CPU浪費
await foreach (var message in channel.Reader.ReadAllAsync(cancellationToken)) {
    // 有訊息時立即執行，沒訊息時自動等待
    await ProcessMessage(message);
}
```

### 2. Producer-Consumer Pattern

- **Producer**: MessageQueueSimulator (HTTP POST to `/api/yolo`, `/api/dse`, `/api/alert`)
- **Buffer**: `Channel<T>` (Bounded, capacity: 1000)
- **Consumer**: BroadcastService (讀取Channel並廣播給WebSocket clients)

### 3. Channel Configuration

```csharp
// Bounded Channel with DropOldest
Channel.CreateBounded<YoloResult>(new BoundedChannelOptions(1000) {
    FullMode = BoundedChannelFullMode.DropOldest  // 保證即時性
});
```

**Why DropOldest?**
- 適合即時監控場景
- 保證接收到最新資料
- 避免記憶體無限增長

## Coding Guidelines

### When modifying Broadcast Services

1. **Always use Channel, not List**
   ```csharp
   // ✅ Good
   await foreach (var msg in _channelService.YoloChannel.Reader.ReadAllAsync(stoppingToken))
   
   // ❌ Bad
   while (true) { if (_list.Count > 0) ... }
   ```

2. **Handle no-client scenario**
   ```csharp
   if (_clients.Count == 0) {
       // 沒有client時仍然消費訊息，避免堆積
       continue;
   }
   ```

3. **Use BackgroundService for lifecycle management**
   ```csharp
   public class YoloBroadcastService : BackgroundService {
       protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
           // 應用程式啟動時自動執行，關閉時自動停止
       }
   }
   ```

### When adding new message types

1. Add model to `Shared/Models/`
2. Add Channel to `MessageChannelService`
   ```csharp
   public Channel<NewMessage> NewChannel { get; } = 
       Channel.CreateBounded<NewMessage>(new BoundedChannelOptions(1000) {
           FullMode = BoundedChannelFullMode.DropOldest
       });
   ```
3. Create `NewBroadcastService` in `WebSocketServer/Services/`
4. Create `NewWebSocketHandler` in `WebSocketServer/Handlers/`
5. Register in `Program.cs`:
   ```csharp
   builder.Services.AddHostedService<NewBroadcastService>();
   builder.Services.AddSingleton<NewBroadcastService>();
   ```

### Error Handling

```csharp
// WebSocket發送錯誤
try {
    await client.SendAsync(message, ...);
} catch {
    disconnectedClients.Add(client);  // 稍後清理
}
```

## Important Notes

### Memory Management
- Channel capacity: 1000 messages (可根據訊息速度調整)
- FullMode: DropOldest (適合即時性需求)
- 記憶體使用: ~80MB (Bounded Channel控制)

### Performance
- CPU使用率: <5% (vs List+While Loop的10-30%)
- 延遲: <1ms (vs While Loop的100-500ms)
- 線程安全: Channel內建保證

### Message Flow
```
MessageQueueSimulator 
  → HTTP POST 
  → WebSocketServer API 
  → Channel.Writer.WriteAsync() 
  → Channel<T> 
  → await foreach (Channel.Reader...) 
  → BroadcastService 
  → WebSocket.SendAsync() 
  → Client
```

## Testing

### Run the demo
```bash
# Terminal 1: Start WebSocket Server
cd WebSocketServer
dotnet run

# Terminal 2: Start Message Queue Simulator
cd MessageQueueSimulator
dotnet run

# Terminal 3: Start WebSocket Client
cd WebSocketClient
dotnet run
```

### Endpoints
- WebSocket Server: `http://localhost:7000`
- WebSocket Endpoints:
  - `ws://localhost:7000/ws/yolo` (YOLO偵測結果)
  - `ws://localhost:7000/ws/analysis` (DSE分析結果)
  - `ws://localhost:7000/ws/alerts` (告警訊息)

## Real-World Usage

To replace MessageQueueSimulator with real RabbitMQ:

```csharp
// Install: RabbitMQ.Client
public class RabbitMQConsumer : BackgroundService {
    protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
        var factory = new ConnectionFactory { HostName = "localhost" };
        using var connection = factory.CreateConnection();
        using var channel = connection.CreateModel();
        
        var consumer = new EventingBasicConsumer(channel);
        consumer.Received += async (model, ea) => {
            var result = JsonSerializer.Deserialize<YoloResult>(...);
            
            // 關鍵：寫入Channel (不是List)
            await _channelService.YoloChannel.Writer.WriteAsync(result);
            
            channel.BasicAck(ea.DeliveryTag, false);
        };
        
        channel.BasicConsume("yolo.results", autoAck: false, consumer);
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}
```

## Documentation

- **README.md** - Quick start guide
- **docs/channel-guide.md** - Channel技術完整指南 ⭐
- **docs/ARCHITECTURE.md** - System architecture
- **docs/instructions.md** - Detailed usage guide

## Preferences for Code Generation

1. **Always prefer Channel over List** for message buffering
2. **Use BackgroundService** for long-running tasks
3. **Add Chinese comments** for Channel-related code
4. **Use `await foreach`** for Channel.Reader
5. **Handle cancellation** with CancellationToken
6. **Clean up disconnected clients** in broadcast services

---

**Remember:** This project showcases Channel as a superior alternative to List + While Loop for producer-consumer scenarios. When suggesting code changes, maintain this core design pattern.
