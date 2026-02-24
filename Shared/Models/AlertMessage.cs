namespace Shared.Models;

/// <summary>
/// 告警訊息
/// </summary>
public class AlertMessage
{
    /// <summary>
    /// 告警時間戳
    /// </summary>
    public DateTime Timestamp { get; set; }

    /// <summary>
    /// 告警等級
    /// </summary>
    public AlertLevel Level { get; set; }

    /// <summary>
    /// 告警來源（攝影機 ID 或系統名稱）
    /// </summary>
    public string Source { get; set; } = string.Empty;

    /// <summary>
    /// 告警訊息內容
    /// </summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>
    /// 告警類型
    /// </summary>
    public string AlertType { get; set; } = string.Empty;

    /// <summary>
    /// 額外資訊
    /// </summary>
    public Dictionary<string, object> AdditionalInfo { get; set; } = new();
}

/// <summary>
/// 告警等級
/// </summary>
public enum AlertLevel
{
    Info,
    Warning,
    Critical
}
