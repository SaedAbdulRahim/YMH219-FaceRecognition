using OpenCvSharp;
using OpenCvSharp.Extensions;
using FaceRecognition.Models;
using FaceRecognition.Services;
using DrawingSize = System.Drawing.Size;
using DrawingPoint = System.Drawing.Point;

namespace FaceRecognition.Forms;

/// <summary>
/// Kamera akışı veya seçilen resim üzerinde OpenCV ile yüz tespiti, LBPH yüz tanıma,
/// yeni eğitim örneği ekleme ve algılanan yüzleri klasöre kaydetme arayüzü.
/// </summary>
public class MainForm : Form
{
    private readonly FaceRecognitionEngine _engine;
    private readonly CameraCaptureService _camera = new();

    private Mat? _currentRawFrame;
    private List<DetectedFaceResult> _currentDetections = new();
    private int _isProcessingCameraFrame;

    // Üst kontrol çubuğu
    private readonly Button _btnStartCam;
    private readonly Button _btnStopCam;
    private readonly Button _btnSelectImage;
    private readonly ComboBox _cmbQuickSamples;
    private readonly Button _btnExportFaces;
    private readonly Label _lblStatus;

    // Hata bandı
    private readonly Panel _errorBanner;
    private readonly Label _lblErrorText;

    // Sol görüntü alanı
    private readonly PictureBox _picViewport;
    private readonly Label _lblFrameSummary;

    // Sağ sonuç ve eğitim alanı
    private readonly ListView _lvDetections;
    private readonly ListView _lvDataset;
    private readonly TextBox _txtNewLabel;
    private readonly Button _btnAddSample;
    private readonly Button _btnRetrain;

    public FaceRecognitionEngine Engine => _engine;
    public CameraCaptureService Camera => _camera;

    public MainForm()
    {
        Text = "YMH219 - OpenCV ile Yüz Algılama ve Tanıma";
        ClientSize = new DrawingSize(1140, 660);
        MinimumSize = new DrawingSize(1040, 580);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(241, 245, 249);
        Font = new Font("Segoe UI", 9.5f);

        string baseDir = AppContext.BaseDirectory;
        string cascadePath = Path.Combine(baseDir, "Assets", "haarcascade_frontalface_default.xml");
        string datasetDir = Path.Combine(baseDir, "Dataset");
        _engine = new FaceRecognitionEngine(cascadePath, datasetDir);

        // --- Üst Kontrol Barı ---
        var topBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 58,
            BackColor = Color.FromArgb(15, 23, 42),
            Padding = new Padding(12, 10, 12, 10)
        };

        var leftTools = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            WrapContents = false,
            BackColor = Color.Transparent
        };

        _btnStartCam = CreateStyledButton("Kamera Başlat", new DrawingSize(132, 34), Color.FromArgb(22, 163, 74));
        _btnStartCam.Click += (_, _) => StartCamera();

        _btnStopCam = CreateStyledButton("Kamera Durdur", new DrawingSize(142, 34), Color.FromArgb(220, 38, 38));
        _btnStopCam.Enabled = false;
        _btnStopCam.Click += (_, _) => _camera.Stop();

        _btnSelectImage = CreateStyledButton("Görüntü Seç", new DrawingSize(114, 34), Color.FromArgb(37, 99, 235));
        _btnSelectImage.Click += BtnSelectImage_Click;

        var lblSample = new Label
        {
            Text = "Hazır Örnek:",
            ForeColor = Color.FromArgb(203, 213, 225),
            AutoSize = true,
            Margin = new Padding(6, 8, 4, 0)
        };

        _cmbQuickSamples = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 155,
            Margin = new Padding(0, 5, 8, 0)
        };
        _cmbQuickSamples.SelectedIndexChanged += CmbQuickSamples_SelectedIndexChanged;

        _btnExportFaces = CreateStyledButton("Yüzleri Kaydet", new DrawingSize(124, 34), Color.FromArgb(124, 58, 237));
        _btnExportFaces.Click += BtnExportFaces_Click;

        leftTools.Controls.AddRange(new Control[]
        {
            _btnStartCam, _btnStopCam, _btnSelectImage, lblSample, _cmbQuickSamples, _btnExportFaces
        });

        _lblStatus = new Label
        {
            Text = "● Durum: Başlatılıyor...",
            ForeColor = Color.FromArgb(74, 222, 128),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Dock = DockStyle.Right,
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleRight
        };

        topBar.Controls.Add(_lblStatus);
        topBar.Controls.Add(leftTools);

        // --- Hata Bandı ---
        _errorBanner = new Panel
        {
            Dock = DockStyle.Top,
            Height = 38,
            BackColor = Color.FromArgb(254, 226, 226),
            Padding = new Padding(14, 6, 14, 6),
            Visible = false
        };

        var btnCloseErr = new Button
        {
            Text = "✕",
            Dock = DockStyle.Right,
            Width = 30,
            FlatStyle = FlatStyle.Flat,
            ForeColor = Color.FromArgb(153, 27, 27)
        };
        btnCloseErr.FlatAppearance.BorderSize = 0;
        btnCloseErr.Click += (_, _) => _errorBanner.Visible = false;

        _lblErrorText = new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(153, 27, 27),
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        _errorBanner.Controls.Add(_lblErrorText);
        _errorBanner.Controls.Add(btnCloseErr);

        // --- Alt Etik Kapsam Bilgisi ---
        var footer = new Label
        {
            Text = "Etik Kapsam: Bu uygulama yalnızca ders kapsamında yerel/gönüllü örneklerle demonstrasyon amaçlı geliştirilmiştir.",
            Dock = DockStyle.Bottom,
            Height = 26,
            BackColor = Color.FromArgb(226, 232, 240),
            ForeColor = Color.FromArgb(71, 85, 105),
            Font = new Font("Segoe UI", 8.5f, FontStyle.Italic),
            TextAlign = ContentAlignment.MiddleCenter
        };

        // --- Ana İki Sütunlu Alan ---
        var mainGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(12)
        };
        mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 63f));
        mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 37f));
        mainGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        // Sol Kart: Görüntü / Kamera Önizleme
        var leftCard = CreateCard("Kamera / Seçilen Görüntü Önizleme", out var leftBody);

        _lblFrameSummary = new Label
        {
            Text = "Görüntü bekleniyor. 'Görüntü Seç', 'Hazır Örnek' veya 'Kamera Başlat' kullanabilirsiniz.",
            Dock = DockStyle.Bottom,
            Height = 28,
            ForeColor = Color.FromArgb(30, 41, 59),
            Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };

        _picViewport = new PictureBox
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(15, 23, 42),
            SizeMode = PictureBoxSizeMode.Zoom,
            BorderStyle = BorderStyle.FixedSingle
        };

        leftBody.Controls.Add(_picViewport);
        leftBody.Controls.Add(_lblFrameSummary);

        // Sağ Kart: Tanıma Sonuçları + Veri Kümesi ve Eğitim
        var rightCard = CreateCard("Algılama Sonuçları ve Yerel Eğitim Kümesi", out var rightBody);

        var rightLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5
        };
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22f));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 48f));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24f));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 32f));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 102f));

        var lblDetHeader = new Label
        {
            Text = "Karede Algılanan Yüzler:",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = Color.FromArgb(30, 41, 59)
        };

        _lvDetections = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true
        };
        _lvDetections.Columns.Add("#", 32);
        _lvDetections.Columns.Add("Tahmin Edilen Etiket", 132);
        _lvDetections.Columns.Add("Güven Skoru", 92);
        _lvDetections.Columns.Add("Konum", 105);

        var lblDataHeader = new Label
        {
            Text = "Kayıtlı Örnek Sınıflar (LBPH Veri Kümesi):",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = Color.FromArgb(30, 41, 59),
            TextAlign = ContentAlignment.BottomLeft
        };

        _lvDataset = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true
        };
        _lvDataset.Columns.Add("Etiket / Kişi Adı", 220);
        _lvDataset.Columns.Add("Örnek Sayısı", 120);

        // Basit Eğitim / Veri Ekleme Kutusu
        var trainBox = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(248, 250, 252),
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(8, 6, 8, 6)
        };

        var lblTrainTitle = new Label
        {
            Text = "Yeni Yüz Örneği Ekle ve Modeli Eğit:",
            Dock = DockStyle.Top,
            Height = 20,
            Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
            ForeColor = Color.FromArgb(30, 41, 59)
        };

        var trainRow1 = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 32,
            ColumnCount = 2
        };
        trainRow1.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        trainRow1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        trainRow1.Controls.Add(new Label
        {
            Text = "Etiket Adı:",
            AutoSize = true,
            Margin = new Padding(0, 6, 6, 0)
        }, 0, 0);

        _txtNewLabel = new TextBox
        {
            PlaceholderText = "Örn: Ogrenci_Saed veya Gonullu_3",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 3, 0, 0)
        };
        trainRow1.Controls.Add(_txtNewLabel, 1, 0);

        var trainRow2 = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 34,
            WrapContents = false
        };

        _btnAddSample = CreateStyledButton("Yüzü Ekle & Eğit", new DrawingSize(156, 30), Color.FromArgb(22, 163, 74));
        _btnAddSample.Click += BtnAddSample_Click;

        _btnRetrain = CreateStyledButton("Modeli Yenile", new DrawingSize(130, 30), Color.FromArgb(71, 85, 105));
        _btnRetrain.Click += (_, _) => ReloadAndTrainDataset();

        trainRow2.Controls.AddRange(new Control[] { _btnAddSample, _btnRetrain });

        trainBox.Controls.Add(trainRow2);
        trainBox.Controls.Add(trainRow1);
        trainBox.Controls.Add(lblTrainTitle);

        rightLayout.Controls.Add(lblDetHeader, 0, 0);
        rightLayout.Controls.Add(_lvDetections, 0, 1);
        rightLayout.Controls.Add(lblDataHeader, 0, 2);
        rightLayout.Controls.Add(_lvDataset, 0, 3);
        rightLayout.Controls.Add(trainBox, 0, 4);

        rightBody.Controls.Add(rightLayout);

        mainGrid.Controls.Add(leftCard, 0, 0);
        mainGrid.Controls.Add(rightCard, 1, 0);

        Controls.Add(mainGrid);
        Controls.Add(footer);
        Controls.Add(_errorBanner);
        Controls.Add(topBar);

        // --- Kamera Olayları ---
        _camera.FrameCaptured += Camera_FrameCaptured;
        _camera.ErrorOccurred += Camera_ErrorOccurred;
        _camera.StateChanged += Camera_StateChanged;

        Shown += MainForm_Shown;
    }

    private void MainForm_Shown(object? sender, EventArgs e)
    {
        InitializeModelsAndSamples();
    }

    public void InitializeModelsAndSamples()
    {
        try
        {
            _engine.InitializeCascade();
            ReloadAndTrainDataset();
            PopulateQuickSamples();
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
            _lblStatus.Text = "● Durum: Model Hatası";
            _lblStatus.ForeColor = Color.FromArgb(248, 113, 113);
        }
    }

    private void ReloadAndTrainDataset()
    {
        try
        {
            var classes = _engine.TrainFromDataset();
            _lvDataset.BeginUpdate();
            _lvDataset.Items.Clear();
            foreach (var c in classes)
            {
                var item = new ListViewItem(c.Label);
                item.SubItems.Add($"{c.SampleCount} adet");
                _lvDataset.Items.Add(item);
            }
            _lvDataset.EndUpdate();

            _lblStatus.Text = _engine.IsRecognizerTrained
                ? $"● Model Hazır ({classes.Count} Etiket Eğitildi)"
                : "● Algılayıcı Hazır (Tanıma İçin Örnek Ekleyin)";
            _lblStatus.ForeColor = Color.FromArgb(74, 222, 128);
        }
        catch (Exception ex)
        {
            ShowError($"Veri kümesi eğitilirken hata oluştu: {ex.Message}");
        }
    }

    private void PopulateQuickSamples()
    {
        string samplesDir = Path.Combine(AppContext.BaseDirectory, "Assets", "Samples");
        _cmbQuickSamples.Items.Clear();
        _cmbQuickSamples.Items.Add("(Örnek Görüntü Seçin)");

        if (Directory.Exists(samplesDir))
        {
            foreach (string file in Directory.GetFiles(samplesDir).OrderBy(f => f))
            {
                _cmbQuickSamples.Items.Add(Path.GetFileName(file));
            }
        }
        _cmbQuickSamples.SelectedIndex = 0;
    }

    public void LoadImageFromFile(string imagePath)
    {
        if (!File.Exists(imagePath))
        {
            ShowError($"Seçilen görüntü dosyası bulunamadı: {imagePath}");
            return;
        }

        if (_camera.IsRunning)
        {
            _camera.Stop();
        }

        _errorBanner.Visible = false;
        Mat loaded = Cv2.ImRead(imagePath);
        if (loaded.Empty())
        {
            loaded.Dispose();
            ShowError("Seçilen dosya geçerli bir görüntü formatında değil.");
            return;
        }

        DisplayAndAnalyzeFrame(loaded, Path.GetFileName(imagePath));
    }

    public bool StartCamera()
    {
        _errorBanner.Visible = false;
        return _camera.Start(0);
    }

    private void BtnSelectImage_Click(object? sender, EventArgs e)
    {
        string samplesDir = Path.Combine(AppContext.BaseDirectory, "Assets", "Samples");
        using var dialog = new OpenFileDialog
        {
            Title = "Yüz Algılama İçin Görüntü Seçin",
            Filter = "Görüntü Dosyaları (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp",
            InitialDirectory = Directory.Exists(samplesDir) ? samplesDir : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            LoadImageFromFile(dialog.FileName);
        }
    }

    private void CmbQuickSamples_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_cmbQuickSamples.SelectedIndex <= 0 || _cmbQuickSamples.SelectedItem is not string fileName)
        {
            return;
        }

        string fullPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Samples", fileName);
        LoadImageFromFile(fullPath);
    }

    private void BtnAddSample_Click(object? sender, EventArgs e)
    {
        if (_currentRawFrame == null || _currentRawFrame.Empty())
        {
            ShowError("Önce kamerayı başlatın veya bir görüntü seçin.");
            return;
        }

        string label = _txtNewLabel.Text.Trim();
        if (string.IsNullOrWhiteSpace(label))
        {
            ShowError("Lütfen eklenecek yüz için bir kişi/etiket adı yazın.");
            return;
        }

        try
        {
            _errorBanner.Visible = false;
            _engine.AddSampleFromFrame(_currentRawFrame, label);
            ReloadAndTrainDataset();

            // Mevcut kareyi yeni modelle tekrar analiz et
            DisplayAndAnalyzeFrame(_currentRawFrame.Clone(), "Güncel Kare");
            _txtNewLabel.Clear();
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    private void BtnExportFaces_Click(object? sender, EventArgs e)
    {
        if (_currentRawFrame == null || _currentDetections.Count == 0)
        {
            ShowError("Kaydedilecek algılanmış bir yüz bulunmuyor.");
            return;
        }

        using var dialog = new FolderBrowserDialog
        {
            Description = "Algılanan yüzlerin kaydedileceği klasörü seçin"
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            int count = _engine.SaveDetectedFaces(_currentRawFrame, _currentDetections, dialog.SelectedPath);
            _lblFrameSummary.Text = $"{count} adet algılanan yüz '{dialog.SelectedPath}' klasörüne kaydedildi.";
        }
        catch (Exception ex)
        {
            ShowError($"Yüzler kaydedilirken hata oluştu: {ex.Message}");
        }
    }

    private void Camera_FrameCaptured(Mat frame)
    {
        if (IsDisposed)
        {
            frame.Dispose();
            return;
        }

        if (Interlocked.Exchange(ref _isProcessingCameraFrame, 1) == 1)
        {
            frame.Dispose();
            return;
        }

        BeginInvoke(() =>
        {
            try
            {
                if (!IsDisposed)
                {
                    DisplayAndAnalyzeFrame(frame, "Canlı Kamera");
                }
                else
                {
                    frame.Dispose();
                }
            }
            finally
            {
                Interlocked.Exchange(ref _isProcessingCameraFrame, 0);
            }
        });
    }

    private void DisplayAndAnalyzeFrame(Mat rawFrame, string sourceTitle)
    {
        try
        {
            var (annotated, detections) = _engine.ProcessFrame(rawFrame);

            _currentRawFrame?.Dispose();
            _currentRawFrame = rawFrame;
            _currentDetections = detections;

            var oldImage = _picViewport.Image;
            _picViewport.Image = BitmapConverter.ToBitmap(annotated);
            oldImage?.Dispose();
            annotated.Dispose();

            _lvDetections.BeginUpdate();
            _lvDetections.Items.Clear();
            for (int i = 0; i < detections.Count; i++)
            {
                var d = detections[i];
                var item = new ListViewItem((i + 1).ToString());
                item.SubItems.Add(d.Label);
                item.SubItems.Add(d.IsRecognized ? $"%{d.ConfidencePercent:0.0}" : "-");
                item.SubItems.Add($"{d.BoundingBox.X},{d.BoundingBox.Y} ({d.BoundingBox.Width}x{d.BoundingBox.Height})");
                _lvDetections.Items.Add(item);
            }
            _lvDetections.EndUpdate();

            _lblFrameSummary.Text = detections.Count > 0
                ? $"Kaynak: {sourceTitle}  |  Algılanan Yüz Sayısı: {detections.Count}  |  {string.Join(", ", detections.Select(d => d.SummaryText))}"
                : $"Kaynak: {sourceTitle}  |  Görüntüde yüz algılanmadı.";
        }
        catch (Exception ex)
        {
            rawFrame.Dispose();
            ShowError($"Görüntü işleme hatası: {ex.Message}");
        }
    }

    private void Camera_StateChanged(bool running)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(() => Camera_StateChanged(running));
            return;
        }

        _btnStartCam.Enabled = !running;
        _btnStopCam.Enabled = running;
        _lblStatus.Text = running ? "● Durum: Kamera Aktif" : "● Durum: Kamera Durduruldu";
        _lblStatus.ForeColor = running ? Color.FromArgb(56, 189, 248) : Color.FromArgb(74, 222, 128);
    }

    private void Camera_ErrorOccurred(string msg)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(() => ShowError(msg));
            return;
        }
        ShowError(msg);
    }

    public void ShowError(string msg)
    {
        _lblErrorText.Text = $"⚠ {msg}";
        _errorBanner.Visible = true;
    }

    private static Panel CreateCard(string title, out Panel body)
    {
        var outer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Margin = new Padding(6),
            Padding = new Padding(12, 10, 12, 10),
            BorderStyle = BorderStyle.FixedSingle
        };

        var header = new Label
        {
            Text = title,
            Dock = DockStyle.Top,
            Height = 28,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42)
        };

        body = new Panel { Dock = DockStyle.Fill };
        outer.Controls.Add(body);
        outer.Controls.Add(header);
        return outer;
    }

    private static Button CreateStyledButton(string text, DrawingSize size, Color backColor)
    {
        var btn = new Button
        {
            Text = text,
            UseMnemonic = false,
            Size = size,
            Margin = new Padding(0, 1, 6, 1),
            FlatStyle = FlatStyle.Flat,
            BackColor = backColor,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderSize = 0;
        return btn;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _camera.Dispose();
        _currentRawFrame?.Dispose();
        _picViewport.Image?.Dispose();
        _engine.Dispose();
        base.OnFormClosing(e);
    }
}
