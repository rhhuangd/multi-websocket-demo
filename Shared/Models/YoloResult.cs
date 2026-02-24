namespace Shared.Models;

/// <summary>
/// YOLO 物件偵測結果
/// </summary>
public class YoloResult
{
    /// <summary>
    /// 偵測時間戳
    /// </summary>
    public DateTime Timestamp { get; set; }

    /// <summary>
    /// 攝影機 ID
    /// </summary>
    public string CameraId { get; set; } = string.Empty;

    /// <summary>
    /// 偵測到的物件列表
    /// </summary>
    public List<DetectedObject> DetectedObjects { get; set; } = new();

    /// <summary>
    /// 推論耗時（毫秒）
    /// </summary>
    public int InferenceTimeMs { get; set; }
}

/// <summary>
/// 偵測到的物件
/// </summary>
public class DetectedObject
{
    /// <summary>
    /// 物件類別（person, car, dog, etc.）
    /// </summary>
    public string Class { get; set; } = string.Empty;

    /// <summary>
    /// 信心度 (0.0 ~ 1.0)
    /// </summary>
    public float Confidence { get; set; }

    /// <summary>
    /// 邊界框座標
    /// </summary>
    public BoundingBox BoundingBox { get; set; } = new();
}

/// <summary>
/// 邊界框
/// </summary>
public class BoundingBox
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
}
