namespace Shared.Models;

/// <summary>
/// DSE (Deep Stream Engine) 分析結果
/// </summary>
public class DseResult
{
    /// <summary>
    /// 分析時間戳
    /// </summary>
    public DateTime Timestamp { get; set; }

    /// <summary>
    /// 攝影機 ID
    /// </summary>
    public string CameraId { get; set; } = string.Empty;

    /// <summary>
    /// 分析類型（行為分析、人流統計等）
    /// </summary>
    public string AnalysisType { get; set; } = string.Empty;

    /// <summary>
    /// 分析結果資料
    /// </summary>
    public AnalysisData Data { get; set; } = new();

    /// <summary>
    /// 可信度分數 (0.0 ~ 1.0)
    /// </summary>
    public float ConfidenceScore { get; set; }
}

/// <summary>
/// 分析資料
/// </summary>
public class AnalysisData
{
    /// <summary>
    /// 人數統計
    /// </summary>
    public int PersonCount { get; set; }

    /// <summary>
    /// 車輛數統計
    /// </summary>
    public int VehicleCount { get; set; }

    /// <summary>
    /// 異常行為檢測
    /// </summary>
    public List<string> AnomalyDetected { get; set; } = new();

    /// <summary>
    /// 額外的分析元資料
    /// </summary>
    public Dictionary<string, object> Metadata { get; set; } = new();
}
