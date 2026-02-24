using System.Threading.Channels;
using Shared.Models;

namespace Shared;

/// <summary>
/// Message Channel 服務 - 管理所有訊息通道
/// 
/// Channel 是什麼？
/// - Channel 是 .NET 提供的「生產者-消費者」模式實作
/// - 類似一個線程安全的佇列，但效能更好
/// - 支援 async/await，不會浪費 CPU
/// 
/// 為什麼使用 Channel？
/// - ✅ 事件驅動：有訊息時自動觸發，沒訊息時不浪費 CPU（vs While Loop 持續輪詢）
/// - ✅ 線程安全：多個執行緒可以同時讀寫，不需要手動加鎖
/// - ✅ 背壓控制：可以限制佇列大小，避免記憶體爆掉
/// - ✅ 低延遲：幾乎即時（<1ms），比 While Loop 的 100-500ms 快很多
/// </summary>
public class MessageChannelService
{
    // Channel<T> 的組成：
    // - Writer：用來寫入訊息（生產者）
    // - Reader：用來讀取訊息（消費者）

    /// <summary>
    /// YOLO 偵測結果的訊息通道
    /// 
    /// Bounded Channel 參數說明：
    /// - 容量：1000 筆訊息
    /// - FullMode.DropOldest：當佇列滿了，自動丟棄最舊的訊息（保證即時性）
    /// 
    /// 其他 FullMode 選項：
    /// - DropWrite：丟棄新訊息（保留舊訊息）
    /// - Wait：阻塞生產者，等待空間（保證不丟失訊息）
    /// </summary>
    public Channel<YoloResult> YoloChannel { get; } = Channel.CreateBounded<YoloResult>(
        new BoundedChannelOptions(1000)
        {
            FullMode = BoundedChannelFullMode.DropOldest
        });

    /// <summary>
    /// DSE 分析結果的訊息通道
    /// </summary>
    public Channel<DseResult> DseChannel { get; } = Channel.CreateBounded<DseResult>(
        new BoundedChannelOptions(1000)
        {
            FullMode = BoundedChannelFullMode.DropOldest
        });

    /// <summary>
    /// 告警訊息的訊息通道
    /// </summary>
    public Channel<AlertMessage> AlertChannel { get; } = Channel.CreateBounded<AlertMessage>(
        new BoundedChannelOptions(500)  // 告警訊息較少，設定較小容量
        {
            FullMode = BoundedChannelFullMode.DropOldest
        });

    // 如何使用這些 Channel？
    //
    // === 生產者（寫入訊息）===
    // var yoloResult = new YoloResult { ... };
    // await YoloChannel.Writer.WriteAsync(yoloResult);
    // 
    // === 消費者（讀取訊息）===
    // await foreach (var message in YoloChannel.Reader.ReadAllAsync())
    // {
    //     // 有新訊息時會自動執行到這裡
    //     // 沒有訊息時會自動等待（不浪費 CPU）
    //     await ProcessMessage(message);
    // }
}
