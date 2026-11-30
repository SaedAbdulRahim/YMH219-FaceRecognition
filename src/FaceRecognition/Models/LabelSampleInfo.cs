namespace FaceRecognition.Models;

/// <summary>
/// Yerel eğitim veri kümesindeki bir sınıfın (etiketin) özet bilgisi.
/// </summary>
public class LabelSampleInfo
{
    public string Label { get; init; } = string.Empty;
    public int SampleCount { get; init; }
}
