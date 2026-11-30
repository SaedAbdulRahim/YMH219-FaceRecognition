using OpenCvSharp;

namespace FaceRecognition.Models;

/// <summary>
/// Tek bir karede tespit edilen yüzün konum, tahmin edilen etiket ve güven skoru bilgisi.
/// </summary>
public class DetectedFaceResult
{
    public Rect BoundingBox { get; init; }
    public string Label { get; init; } = "Bilinmeyen";
    public double Distance { get; init; }
    public double ConfidencePercent { get; init; }
    public bool IsRecognized { get; init; }

    public string SummaryText => IsRecognized
        ? $"{Label} (%{ConfidencePercent:0} Güven)"
        : $"Bilinmeyen (Mesafe: {Distance:0.0})";
}
