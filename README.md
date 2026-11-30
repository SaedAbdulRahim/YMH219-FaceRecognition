# 👤 YMH219 - OpenCV ile Yüz Algılama ve Tanıma Uygulaması

![C#](https://img.shields.io/badge/C%23-239120?style=for-the-badge&logo=csharp&logoColor=white)
![.NET](https://img.shields.io/badge/.NET%2010.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)
![Windows Forms](https://img.shields.io/badge/Windows%20Forms-0078D6?style=for-the-badge&logo=windows&logoColor=white)
![OpenCvSharp](https://img.shields.io/badge/NuGet-OpenCvSharp4-5C3EE8?style=for-the-badge&logo=opencv&logoColor=white)

**Nesne Tabanlı Programlama (YMH 219)** dersi kapsamında geliştirilmiş; **OpenCvSharp4** kütüphanesiyle web kamerasından veya seçilen resim dosyalarından çoklu yüz tespiti (**Haar Cascade**) yapan ve yerel örnek veri kümesi üzerinde **LBPH (Local Binary Patterns Histograms)** algoritmasıyla yüz tanıma / etiketleme gerçekleştiren C# Windows Forms masaüstü uygulamasıdır.

---

## 🛠️ Kullanılan Teknolojiler ve NuGet Paketleri

| Kategori | Teknoloji / Kütüphane |
| :--- | :--- |
| **Programlama Dili** | C# |
| **Platform & Çerçeve** | .NET 10.0 (`net10.0-windows` - Windows Forms) |
| **Görüntü İşleme (NuGet)** | `OpenCvSharp4` (`4.14.0.20261127`) |
| **WinForms Dönüştürücü (NuGet)** | `OpenCvSharp4.Extensions` (`BitmapConverter`) |
| **Yerel OpenCV Çalışma Zamanı** | `OpenCvSharp4.runtime.win` |
| **Yüz Algılama & Tanıma** | `CascadeClassifier` (`haarcascade_frontalface_default.xml`) + `LBPHFaceRecognizer` |

---

## 🧱 Nesne Tabanlı Sınıf Tasarımı

| Sınıf / Tür | Sorumluluk |
| :--- | :--- |
| `DetectedFaceResult` | Tespit edilen yüzün dikdörtgen koordinatlarını (`BoundingBox`), tahmin edilen etiketi (`Label`), LBPH mesafesini ve yüzde güven skorunu (`ConfidencePercent`) tutar. |
| `LabelSampleInfo` | Yerel eğitim kümesindeki her bir sınıfın (`Demir`, `Selin`, vb.) adını ve örnek görüntü sayısını temsil eder. |
| `FaceRecognitionEngine` | Haar Cascade modelini yükler, `Dataset/` altındaki sınıflarla `LBPHFaceRecognizer` modelini eğitir, kare üzerinde çoklu yüz tespiti/tanıma yapar, yeni yüz örneği ekler ve algılanan yüzleri klasöre kırparak kaydeder. |
| `CameraCaptureService` | `VideoCapture` ile arka planda kamera akışını yönetir (`IDisposable`) ve kamera erişim hatalarını yakalar. |
| `MainForm` | `PictureBox` önizlemesi, sonuç ve veri kümesi tabloları, yeni eğitim verisi ekleme kutusu ve hata bildirim bandını koordine eder. |

---

## ✨ Uygulamanın Temel Özellikleri

- **Kamera ve Resim Dosyası Desteği:** **Kamera Başlat / Kamera Durdur** butonlarıyla canlı kamera akışı veya **Görüntü Seç** / **Hazır Örnek** menüsüyle yerel resim analizi.
- **Çoklu Yüz Algılama ve Dikdörtgen İşaretleme:** Aynı karedeki birden fazla yüz tespit edilerek dikdörtgen ve etiket başlığıyla işaretlenir.
- **Yerel Örnek Küme ile LBPH Yüz Tanıma:** Proje içinde hazır gelen 2 sentetik örnek sınıf (`Demir` ve `Selin`) ile uygulama açılır açılmaz tanıma ve **güven skoru (`%`)** gösterimi yapılır.
- **Canlı Eğitim / Veri Ekleme Ekranı:** Kameradan veya seçilen fotoğraftan tek tıkla yeni kişi etiketi (`Yüzü Ekle & Eğit`) eklenip LBPH modeli anında yeniden eğitilebilir.
- **Algılanan Yüzleri Klasöre Kaydetme:** Karede tespit edilen tüm yüz bölgeleri ayrı `.png` dosyaları olarak seçilen klasöre dışa aktarılabilir.
- **Hata Yönetimi:** Kamera bulunamadığında, model dosyası (`haarcascade_frontalface_default.xml`) eksik olduğunda veya geçersiz dosya seçildiğinde uygulama çökmeden üst uyarı bandında Türkçe hata mesajı gösterilir.

---

## 🚀 Kurulum ve Çalıştırma Adımları

1. Depoyu bilgisayarınıza klonlayın:
   ```bash
   git clone https://github.com/SaedAbdulRahim/YMH219-FaceRecognition.git
   cd YMH219-FaceRecognition
   ```
2. **`FaceRecognition.slnx`** dosyasını **Visual Studio** ile açıp **`F5`** tuşuna basın **veya** terminalden başlatın:
   ```bash
   dotnet run --project src/FaceRecognition/FaceRecognition.csproj
   ```
3. Üst menüdeki **Hazır Örnek** açılır listesinden örnek test karelerini seçebilir, **Görüntü Seç** ile kendi fotoğrafınızı yükleyebilir veya **Kamera Başlat** ile canlı kamerayı açabilirsiniz.

---

## 📸 Ekran Görüntüleri

### 1. Aynı Karede Çoklu Yüz Algılama, Etiketleme ve Güven Skoru Gösterimi
![Çoklu Yüz Algılama ve Tanıma](screenshots/01-coklu-yuz-algilama-tanima.png)

### 2. Tekli Portre Tanıma ve Yerel Eğitim Veri Kümesi Paneli
![Tekli Yüz Tanıma](screenshots/02-tekli-yuz-tanima.png)

### 3. Kamera / Dosya Erişim Hatası Bildirimi
![Hata Bildirimi](screenshots/03-hata-bildirimi.png)

---

## 🔒 Kapsam, Etik Sınırlar ve Bilinen Sınırlamalar

- **Etik Kapsam:** Bu uygulama yalnızca YMH 219 dersi kapsamında eğitsel demonstrasyon amacıyla geliştirilmiştir. Depodaki örnek veri kümesi tamamen yapay/sentetik portrelerden oluşturulmuştur; izinsiz kimlik takibi, gizli görüntü toplama veya ağ üzerinden veri gönderimi kesinlikle içermez.
- **Sınırlamalar:** Haar Cascade + LBPH yöntemi aydınlatma açısı ve aşırı baş dönüşlerine karşı derin öğrenme tabanlı modellere kıyasla daha duyarlıdır; en iyi sonuç önden ve dengeli ışıkta alınır.

---

## 👤 Öğrenci Bilgileri

- **Ad Soyad:** Saed Abdul Rahim
- **Öğrenci Numarası:** 260541332
