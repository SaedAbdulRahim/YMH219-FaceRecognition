using OpenCvSharp;
using OpenCvSharp.Face;
using FaceRecognition.Models;
using CvSize = OpenCvSharp.Size;
using CvPoint = OpenCvSharp.Point;

namespace FaceRecognition.Services;

/// <summary>
/// Haar Cascade ile çoklu yüz tespiti ve LBPH (Local Binary Patterns Histograms)
/// algoritması ile yerel veri kümesi üzerinden yüz tanıma işlemlerini yürütür.
/// </summary>
public class FaceRecognitionEngine : IDisposable
{
    private const int NormalizedFaceSize = 128;
    private const double RecognitionDistanceThreshold = 92.0;

    private readonly string _cascadePath;
    private readonly string _datasetRoot;
    private readonly object _syncLock = new();

    private CascadeClassifier? _faceCascade;
    private LBPHFaceRecognizer? _recognizer;
    private readonly Dictionary<int, string> _idToLabel = new();

    public bool IsCascadeLoaded => _faceCascade != null;
    public bool IsRecognizerTrained { get; private set; }
    public string DatasetDirectory => _datasetRoot;

    public FaceRecognitionEngine(string cascadePath, string datasetRoot)
    {
        _cascadePath = cascadePath;
        _datasetRoot = datasetRoot;
    }

    /// <summary>
    /// Haar Cascade modelini yükler. Model dosyası eksikse açıklayıcı istisna fırlatır.
    /// </summary>
    public void InitializeCascade()
    {
        if (!File.Exists(_cascadePath))
        {
            throw new FileNotFoundException(
                $"Haar Cascade model dosyası bulunamadı: '{_cascadePath}'. Lütfen Assets klasörünü kontrol edin.",
                _cascadePath);
        }

        lock (_syncLock)
        {
            _faceCascade?.Dispose();
            _faceCascade = new CascadeClassifier(_cascadePath);
            if (_faceCascade.Empty())
            {
                _faceCascade.Dispose();
                _faceCascade = null;
                throw new InvalidOperationException("Haar Cascade XML dosyası bozuk veya yüklenemedi.");
            }
        }
    }

    /// <summary>
    /// Dataset klasöründeki alt klasörleri (etiket adları) tarayarak LBPH modelini eğitir.
    /// </summary>
    public IReadOnlyList<LabelSampleInfo> TrainFromDataset()
    {
        EnsureCascadeReady();
        Directory.CreateDirectory(_datasetRoot);

        var trainingFaces = new List<Mat>();
        var trainingLabels = new List<int>();
        var summaries = new List<LabelSampleInfo>();

        lock (_syncLock)
        {
            _idToLabel.Clear();
            IsRecognizerTrained = false;

            string[] classDirs = Directory.GetDirectories(_datasetRoot)
                .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            int currentId = 0;
            foreach (string dir in classDirs)
            {
                string labelName = Path.GetFileName(dir);
                if (string.IsNullOrWhiteSpace(labelName))
                {
                    continue;
                }

                string[] imageFiles = Directory.GetFiles(dir)
                    .Where(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                             || f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
                             || f.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)
                             || f.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase))
                    .ToArray();

                int countForLabel = 0;
                foreach (string imgPath in imageFiles)
                {
                    using Mat img = Cv2.ImRead(imgPath);
                    if (img.Empty())
                    {
                        continue;
                    }

                    Mat? prepared = ExtractOrNormalizeFace(img);
                    if (prepared != null)
                    {
                        trainingFaces.Add(prepared);
                        trainingLabels.Add(currentId);
                        countForLabel++;
                    }
                }

                if (countForLabel > 0)
                {
                    _idToLabel[currentId] = labelName;
                    summaries.Add(new LabelSampleInfo { Label = labelName, SampleCount = countForLabel });
                    currentId++;
                }
            }

            try
            {
                _recognizer?.Dispose();
                _recognizer = null;

                if (trainingFaces.Count >= 2 && _idToLabel.Count >= 1)
                {
                    _recognizer = LBPHFaceRecognizer.Create(radius: 1, neighbors: 8, gridX: 8, gridY: 8);
                    _recognizer.Train(trainingFaces, trainingLabels);
                    IsRecognizerTrained = true;
                }
            }
            finally
            {
                foreach (var m in trainingFaces)
                {
                    m.Dispose();
                }
            }
        }

        return summaries;
    }

    /// <summary>
    /// Verilen görüntüdeki tüm yüzleri tespit eder, tanır ve dikdörtgen + etiket çizer.
    /// </summary>
    public (Mat AnnotatedFrame, List<DetectedFaceResult> Results) ProcessFrame(Mat sourceBgr)
    {
        EnsureCascadeReady();

        Mat annotated = sourceBgr.Clone();
        var results = new List<DetectedFaceResult>();

        lock (_syncLock)
        {
            using var gray = new Mat();
            Cv2.CvtColor(sourceBgr, gray, ColorConversionCodes.BGR2GRAY);
            Cv2.EqualizeHist(gray, gray);

            Rect[] faces = _faceCascade!.DetectMultiScale(
                gray,
                scaleFactor: 1.1,
                minNeighbors: 5,
                flags: HaarDetectionTypes.ScaleImage,
                minSize: new CvSize(48, 48));

            foreach (Rect rect in faces.OrderBy(f => f.X))
            {
                string label = "Bilinmeyen";
                double distance = 999.0;
                double confidence = 0.0;
                bool isRecognized = false;

                if (IsRecognizerTrained && _recognizer != null)
                {
                    using var faceRoi = new Mat(gray, rect);
                    using var resized = new Mat();
                    Cv2.Resize(faceRoi, resized, new CvSize(NormalizedFaceSize, NormalizedFaceSize));

                    _recognizer.Predict(resized, out int predictedId, out double dist);
                    distance = dist;

                    if (predictedId >= 0 && dist <= RecognitionDistanceThreshold && _idToLabel.TryGetValue(predictedId, out string? matchedName))
                    {
                        label = matchedName;
                        isRecognized = true;
                        confidence = Math.Clamp(100.0 - dist * 0.62, 35.0, 99.0);
                    }
                }

                var result = new DetectedFaceResult
                {
                    BoundingBox = rect,
                    Label = label,
                    Distance = distance,
                    ConfidencePercent = confidence,
                    IsRecognized = isRecognized
                };
                results.Add(result);

                DrawAnnotation(annotated, result);
            }
        }

        return (annotated, results);
    }

    /// <summary>
    /// Verilen karedeki en büyük yüzü kırpıp belirtilen etiket klasörüne kaydeder.
    /// </summary>
    public string AddSampleFromFrame(Mat sourceBgr, string rawLabel)
    {
        EnsureCascadeReady();

        string safeLabel = SanitizeFolderName(rawLabel);
        if (string.IsNullOrWhiteSpace(safeLabel))
        {
            throw new ArgumentException("Lütfen geçerli bir kişi/etiket adı girin.");
        }

        using var gray = new Mat();
        Cv2.CvtColor(sourceBgr, gray, ColorConversionCodes.BGR2GRAY);
        Cv2.EqualizeHist(gray, gray);

        Rect[] faces;
        lock (_syncLock)
        {
            faces = _faceCascade!.DetectMultiScale(gray, 1.1, 5, HaarDetectionTypes.ScaleImage, new CvSize(48, 48));
        }

        if (faces.Length == 0)
        {
            throw new InvalidOperationException("Görüntüde kaydedilecek net bir yüz tespit edilemedi.");
        }

        Rect largest = faces.OrderByDescending(r => r.Width * r.Height).First();
        string labelFolder = Path.Combine(_datasetRoot, safeLabel);
        Directory.CreateDirectory(labelFolder);

        string filePath = Path.Combine(labelFolder, $"ornek_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png");
        using var croppedColor = new Mat(sourceBgr, largest);
        Cv2.ImWrite(filePath, croppedColor);
        return filePath;
    }

    /// <summary>
    /// Tespit edilen yüz bölgelerini ayrı bir klasöre görüntü dosyası olarak kaydeder.
    /// </summary>
    public int SaveDetectedFaces(Mat sourceBgr, IEnumerable<DetectedFaceResult> faces, string outputFolder)
    {
        Directory.CreateDirectory(outputFolder);
        int saved = 0;

        foreach (var f in faces)
        {
            Rect safeRect = f.BoundingBox & new Rect(0, 0, sourceBgr.Width, sourceBgr.Height);
            if (safeRect.Width <= 0 || safeRect.Height <= 0)
            {
                continue;
            }

            string tag = SanitizeFolderName(f.Label);
            string fileName = $"{tag}_{DateTime.Now:HHmmss}_{saved + 1}.png";
            using var roi = new Mat(sourceBgr, safeRect);
            Cv2.ImWrite(Path.Combine(outputFolder, fileName), roi);
            saved++;
        }

        return saved;
    }

    private Mat? ExtractOrNormalizeFace(Mat bgrOrGray)
    {
        using var gray = new Mat();
        if (bgrOrGray.Channels() == 1)
        {
            bgrOrGray.CopyTo(gray);
        }
        else
        {
            Cv2.CvtColor(bgrOrGray, gray, ColorConversionCodes.BGR2GRAY);
        }

        Cv2.EqualizeHist(gray, gray);

        // Kırpılmış yüz örneklerini (kareye yakın ROI) doğrudan 128x128 boyutuna getir;
        // geniş kadrajlı fotoğraflarda ise önce yüz bölgesini tespit et.
        var normalized = new Mat();
        if (Math.Abs(gray.Width - gray.Height) <= 40 && gray.Width <= 450)
        {
            Cv2.Resize(gray, normalized, new CvSize(NormalizedFaceSize, NormalizedFaceSize));
            return normalized;
        }

        Rect[] detected = _faceCascade!.DetectMultiScale(gray, 1.1, 4, HaarDetectionTypes.ScaleImage, new CvSize(44, 44));
        if (detected.Length > 0)
        {
            Rect best = detected.OrderByDescending(r => r.Width * r.Height).First();
            using var roi = new Mat(gray, best);
            Cv2.Resize(roi, normalized, new CvSize(NormalizedFaceSize, NormalizedFaceSize));
            return normalized;
        }

        normalized.Dispose();
        return null;
    }

    private static void DrawAnnotation(Mat image, DetectedFaceResult face)
    {
        Scalar boxColor = face.IsRecognized
            ? new Scalar(74, 197, 34)   // Yeşil (BGR)
            : new Scalar(11, 158, 245); // Turuncu (BGR)

        Rect r = face.BoundingBox;
        Cv2.Rectangle(image, r, boxColor, thickness: 3);

        string caption = face.IsRecognized
            ? $"{AsciiSafe(face.Label)} %{face.ConfidencePercent:0}"
            : "Bilinmeyen";

        int baseline = 0;
        CvSize textSize = Cv2.GetTextSize(caption, HersheyFonts.HersheyDuplex, 0.62, 1, out baseline);
        int bannerHeight = textSize.Height + 12;
        int bannerTop = Math.Max(0, r.Y - bannerHeight);

        var bgRect = new Rect(r.X, bannerTop, Math.Max(r.Width, textSize.Width + 14), bannerHeight);
        Cv2.Rectangle(image, bgRect, boxColor, -1);
        Cv2.PutText(
            image,
            caption,
            new CvPoint(r.X + 7, bannerTop + bannerHeight - 7),
            HersheyFonts.HersheyDuplex,
            0.62,
            Scalar.White,
            thickness: 1,
            lineType: LineTypes.AntiAlias);
    }

    private static string AsciiSafe(string text)
    {
        return text
            .Replace('ı', 'i').Replace('İ', 'I')
            .Replace('ğ', 'g').Replace('Ğ', 'G')
            .Replace('ü', 'u').Replace('Ü', 'U')
            .Replace('ş', 's').Replace('Ş', 'S')
            .Replace('ö', 'o').Replace('Ö', 'O')
            .Replace('ç', 'c').Replace('Ç', 'C');
    }

    private static string SanitizeFolderName(string name)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        string cleaned = new string(name.Trim().Where(ch => !invalid.Contains(ch)).ToArray());
        return cleaned.Replace(' ', '_');
    }

    private void EnsureCascadeReady()
    {
        if (_faceCascade == null)
        {
            InitializeCascade();
        }
    }

    public void Dispose()
    {
        lock (_syncLock)
        {
            _faceCascade?.Dispose();
            _recognizer?.Dispose();
            _faceCascade = null;
            _recognizer = null;
        }
    }
}
