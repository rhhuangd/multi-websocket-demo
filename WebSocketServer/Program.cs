using Shared;
using Shared.Models;
using WebSocketServer.Handlers;
using WebSocketServer.Services;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://localhost:7000");

// ===== 註冊服務到依賴注入容器 =====

// 1. MessageChannelService - 管理所有 Channel（單例）
builder.Services.AddSingleton<MessageChannelService>();

// 2. 廣播服務 - 在背景持續運作，從 Channel 讀取訊息並廣播
builder.Services.AddHostedService<YoloBroadcastService>();
builder.Services.AddHostedService<DseBroadcastService>();
builder.Services.AddHostedService<AlertBroadcastService>();

// 為了讓其他地方也能存取廣播服務（如 Handler），註冊為單例
builder.Services.AddSingleton<YoloBroadcastService>();
builder.Services.AddSingleton<DseBroadcastService>();
builder.Services.AddSingleton<AlertBroadcastService>();

// 3. WebSocket Handler
builder.Services.AddSingleton<YoloWebSocketHandler>();
builder.Services.AddSingleton<DseWebSocketHandler>();
builder.Services.AddSingleton<AlertWebSocketHandler>();

var app = builder.Build();

// 啟用 WebSocket 支援
app.UseWebSockets();

// ===== 定義 HTTP API Endpoints（接收 Message Queue Simulator 的訊息）=====
// 這些 API 會將訊息寫入 Channel

app.MapPost("/api/yolo", async (YoloResult result, MessageChannelService channelService) =>
{
    // ===== 寫入 Channel 的關鍵程式碼 =====
    // 
    // WriteAsync 會將訊息寫入 Channel
    // 如果 Channel 是 Bounded 且已滿：
    // - FullMode.DropOldest → 丟棄最舊的訊息，新訊息成功寫入
    // - FullMode.Wait → 等待直到有空間
    // - FullMode.DropWrite → 丟棄新訊息
    
    await channelService.YoloChannel.Writer.WriteAsync(result);
    return Results.Ok();
});

app.MapPost("/api/dse", async (DseResult result, MessageChannelService channelService) =>
{
    await channelService.DseChannel.Writer.WriteAsync(result);
    return Results.Ok();
});

app.MapPost("/api/alert", async (AlertMessage alert, MessageChannelService channelService) =>
{
    await channelService.AlertChannel.Writer.WriteAsync(alert);
    return Results.Ok();
});

// ===== 定義 WebSocket Endpoints =====

app.Map("/ws/yolo", async (HttpContext context, YoloWebSocketHandler handler) =>
{
    if (context.WebSockets.IsWebSocketRequest)
    {
        using var webSocket = await context.WebSockets.AcceptWebSocketAsync();
        await handler.HandleAsync(webSocket);
    }
    else
    {
        context.Response.StatusCode = 400;
    }
});

app.Map("/ws/analysis", async (HttpContext context, DseWebSocketHandler handler) =>
{
    if (context.WebSockets.IsWebSocketRequest)
    {
        using var webSocket = await context.WebSockets.AcceptWebSocketAsync();
        await handler.HandleAsync(webSocket);
    }
    else
    {
        context.Response.StatusCode = 400;
    }
});

app.Map("/ws/alerts", async (HttpContext context, AlertWebSocketHandler handler) =>
{
    if (context.WebSockets.IsWebSocketRequest)
    {
        using var webSocket = await context.WebSockets.AcceptWebSocketAsync();
        await handler.HandleAsync(webSocket);
    }
    else
    {
        context.Response.StatusCode = 400;
    }
});

// 首頁顯示可用的 endpoints
app.MapGet("/", () => new
{
    message = "Multi-WebSocket Server with Channel Integration",
    webSocketEndpoints = new[]
    {
        "ws://localhost:7000/ws/yolo - YOLO 物件偵測結果",
        "ws://localhost:7000/ws/analysis - DSE 分析結果",
        "ws://localhost:7000/ws/alerts - 告警訊息"
    },
    httpApiEndpoints = new[]
    {
        "POST /api/yolo - 接收 YOLO 結果並寫入 Channel",
        "POST /api/dse - 接收 DSE 結果並寫入 Channel",
        "POST /api/alert - 接收告警訊息並寫入 Channel"
    }
});

Console.WriteLine("╔════════════════════════════════════════════════════════════╗");
Console.WriteLine("║   Multi-WebSocket Server Started                          ║");
Console.WriteLine("╠════════════════════════════════════════════════════════════╣");
Console.WriteLine("║   WebSocket Endpoints:                                     ║");
Console.WriteLine("║   • ws://localhost:7000/ws/yolo                            ║");
Console.WriteLine("║   • ws://localhost:7000/ws/analysis                        ║");
Console.WriteLine("║   • ws://localhost:7000/ws/alerts                          ║");
Console.WriteLine("╠════════════════════════════════════════════════════════════╣");
Console.WriteLine("║   使用 Channel 替代 List + While Loop                     ║");
Console.WriteLine("║   ✅ 零 CPU 浪費 (事件驅動)                                ║");
Console.WriteLine("║   ✅ 低延遲 (<1ms)                                         ║");
Console.WriteLine("║   ✅ 線程安全                                              ║");
Console.WriteLine("╚════════════════════════════════════════════════════════════╝");

app.Run();
