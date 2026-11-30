using OpenCvSharp;

namespace FaceRecognition.Services;

/// <summary>
/// Web kamerasından arka planda kare (Mat) yakalayan ve kamera hatalarını
/// güvenli şekilde bildiren servis sınıfı.
/// </summary>
public class CameraCaptureService : IDisposable
{
    private VideoCapture? _capture;
    private CancellationTokenSource? _cts;

    public bool IsRunning { get; private set; }

    public event Action<Mat>? FrameCaptured;
    public event Action<string>? ErrorOccurred;
    public event Action<bool>? StateChanged;

    public bool Start(int cameraIndex = 0)
    {
        if (IsRunning)
        {
            return true;
        }

        try
        {
            _capture = new VideoCapture(cameraIndex, VideoCaptureAPIs.DSHOW);
            if (!_capture.IsOpened())
            {
                _capture.Dispose();
                _capture = new VideoCapture(cameraIndex);
            }

            if (!_capture.IsOpened())
            {
                _capture.Dispose();
                _capture = null;
                ErrorOccurred?.Invoke(
                    "Kamera aygıtına erişilemedi. Bilgisayarınıza bağlı bir web kamerası olduğundan ve başka bir uygulama tarafından kullanılmadığından emin olun.");
                return false;
            }

            _cts = new CancellationTokenSource();
            IsRunning = true;
            StateChanged?.Invoke(true);
            _ = Task.Run(() => CaptureLoopAsync(_cts.Token));
            return true;
        }
        catch (Exception ex)
        {
            Cleanup();
            ErrorOccurred?.Invoke($"Kamera başlatılırken hata oluştu: {ex.Message}");
            return false;
        }
    }

    public void Stop()
    {
        if (!IsRunning)
        {
            return;
        }

        IsRunning = false;
        Cleanup();
        StateChanged?.Invoke(false);
    }

    private async Task CaptureLoopAsync(CancellationToken token)
    {
        using var frame = new Mat();
        try
        {
            while (!token.IsCancellationRequested && _capture != null && _capture.IsOpened())
            {
                if (_capture.Read(frame) && !frame.Empty())
                {
                    FrameCaptured?.Invoke(frame.Clone());
                }
                await Task.Delay(45, token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal durdurma.
        }
        catch (Exception ex)
        {
            ErrorOccurred?.Invoke($"Kamera akışı kesildi: {ex.Message}");
        }
        finally
        {
            if (IsRunning)
            {
                IsRunning = false;
                Cleanup();
                StateChanged?.Invoke(false);
            }
        }
    }

    private void Cleanup()
    {
        try { _cts?.Cancel(); } catch { }
        try { _capture?.Release(); } catch { }
        try { _capture?.Dispose(); } catch { }
        _capture = null;
        _cts = null;
    }

    public void Dispose()
    {
        Stop();
        Cleanup();
    }
}
