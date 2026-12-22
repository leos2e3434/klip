using klick.Services;
using Microsoft.Win32;
using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace klick
{
    public partial class MainWindow : Window
    {
        private BackgroundRemovalService? _bgService;
        private byte[]? _originalBytes;
        private byte[]? _processedBytes;

        private int _imageWidth;
        private int _imageHeight;
        private double _zoomLevel = 1.0;
        private CancellationTokenSource? _toastCts;

        public MainWindow() : this(null, null) { }

        public MainWindow(BackgroundRemovalService? preloadedService, string? initError)
        {
            InitializeComponent();
            if (preloadedService != null)
            {
                _bgService = preloadedService;
            }
            else if (!string.IsNullOrEmpty(initError))
            {
                MessageBox.Show("No se pudo iniciar RMBG-1.4:\n\n" + initError, "Error de motor", MessageBoxButton.OK, MessageBoxImage.Warning);
                SetStatus("Error cargando modelo ONNX", false);
            }
            else
            {
                InitializeEngine();
            }
        }
        private void InitializeEngine()
        {
            try
            {
                _bgService = new BackgroundRemovalService();
            }
            catch (Exception ex)
            {
                MessageBox.Show("No se pudo iniciar RMBG-1.4:\n\n" + ex.Message, "Error de motor", MessageBoxButton.OK, MessageBoxImage.Warning);
                SetStatus("Error cargando modelo ONNX", false);
            }
        }

        private void SetStatus(string text, bool showCheck = false)
        {
            TxtStatus.Text = text;
            StatusCheckBadge.Visibility = showCheck ? Visibility.Visible : Visibility.Collapsed;
        }

        private void LoadImageBytes(byte[] bytes, string sourceLabel)
        {
            _originalBytes = bytes;
            _processedBytes = null;
            _zoomLevel = 1.0;
            ImageZoomTransform.ScaleX = 1.0;
            ImageZoomTransform.ScaleY = 1.0;

            DisplayImage(bytes);
            EmptyStatePanel.Visibility = Visibility.Collapsed;
            PreviewImage.Visibility = Visibility.Visible;
            DimensionsBadge.Visibility = Visibility.Visible;

            BtnRemoveBg.IsEnabled = _bgService != null;
            BtnReset.IsEnabled = false;
            BtnCopy.IsEnabled = true;
            BtnSave.IsEnabled = true;
            SetStatus($"Cargado: {sourceLabel}", false);
        }

        private void DisplayImage(byte[] bytes)
        {
            using var ms = new MemoryStream(bytes);
            var decoder = BitmapDecoder.Create(ms, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            BitmapSource frame = decoder.Frames[0];

            // Convertir a Pbgra32 para que WPF renderice la transparencia real
            var formatted = new FormatConvertedBitmap(frame, System.Windows.Media.PixelFormats.Pbgra32, null, 0);
            formatted.Freeze();

            PreviewImage.Source = formatted;
            _imageWidth = formatted.PixelWidth;
            _imageHeight = formatted.PixelHeight;
            UpdateDimensionsLabel();
        }

        private void UpdateDimensionsLabel()
        {
            int zoomPercent = (int)Math.Round(_zoomLevel * 100);
            TxtImageInfo.Text = $"{zoomPercent}%  ·  {_imageWidth} × {_imageHeight} px";
        }

        // --- Zoom con rueda del mouse y clic en la píldora ---
        private void Canvas_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (PreviewImage.Visibility != Visibility.Visible) return;

            double step = e.Delta > 0 ? 0.15 : -0.15;
            _zoomLevel = Math.Clamp(_zoomLevel + step, 0.25, 4.0);
            ImageZoomTransform.ScaleX = _zoomLevel;
            ImageZoomTransform.ScaleY = _zoomLevel;
            UpdateDimensionsLabel();
        }

        private void DimensionsBadge_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            _zoomLevel = 1.0;
            ImageZoomTransform.ScaleX = 1.0;
            ImageZoomTransform.ScaleY = 1.0;
            UpdateDimensionsLabel();
        }

        // --- Drag & Drop ---
        // --- Drag & Drop (Explorador y Navegadores) ---
        private static readonly HttpClient _httpClient = new HttpClient();

        private void Window_DragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop) ||
                e.Data.GetDataPresent(DataFormats.Bitmap) ||
                e.Data.GetDataPresent("HTML Format") ||
                e.Data.GetDataPresent(DataFormats.Text) ||
                e.Data.GetDataPresent(DataFormats.UnicodeText))
            {
                e.Effects = DragDropEffects.Copy;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
            e.Handled = true;
        }
        private async void Window_Drop(object sender, DragEventArgs e)
        {
            e.Handled = true;

            try
            {
                // 1. Archivo local arrastrado desde el Explorador de Windows
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
                    {
                        string? validFile = files.FirstOrDefault(f =>
                        {
                            string ext = Path.GetExtension(f).ToLowerInvariant();
                            return ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".webp" || ext == ".bmp";
                        }) ?? files[0];

                        if (File.Exists(validFile))
                        {
                            LoadImageBytes(await File.ReadAllBytesAsync(validFile), Path.GetFileName(validFile));
                            return;
                        }
                    }
                }

                // 2. Imagen arrastrada directo desde Chrome / Edge (HTML Format con <img src="...">)
                string? imageUrl = null;
                if (e.Data.GetDataPresent("HTML Format"))
                {
                    string? html = e.Data.GetData("HTML Format") as string;
                    if (!string.IsNullOrEmpty(html))
                    {
                        var match = Regex.Match(html, "<img[^>]+src=[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase);
                        if (match.Success)
                        {
                            imageUrl = System.Net.WebUtility.HtmlDecode(match.Groups[1].Value);
                        }
                    }
                }

                // 3. Si arrastraron una URL directa como texto
                if (string.IsNullOrEmpty(imageUrl) && e.Data.GetDataPresent(DataFormats.UnicodeText))
                {
                    string? text = e.Data.GetData(DataFormats.UnicodeText) as string;
                    if (!string.IsNullOrWhiteSpace(text) && (text.StartsWith("http://") || text.StartsWith("https://") || text.StartsWith("data:image/")))
                    {
                        imageUrl = text.Trim();
                    }
                }

                // Descargar o decodificar la imagen web arrastrada desde Chrome
                if (!string.IsNullOrEmpty(imageUrl))
                {
                    SetStatus("Descargando imagen arrastrada...", false);

                    if (imageUrl.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
                    {
                        int commaIdx = imageUrl.IndexOf(',');
                        if (commaIdx > 0)
                        {
                            byte[] base64Bytes = Convert.FromBase64String(imageUrl[(commaIdx + 1)..]);
                            LoadImageBytes(base64Bytes, "Imagen de navegador");
                            return;
                        }
                    }
                    else
                    {
                        using var request = new HttpRequestMessage(HttpMethod.Get, imageUrl);
                        request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
                        using var response = await _httpClient.SendAsync(request);
                        response.EnsureSuccessStatusCode();

                        byte[] downloadedBytes = await response.Content.ReadAsByteArrayAsync();
                        LoadImageBytes(downloadedBytes, "Imagen desde Chrome");
                        return;
                    }
                }

                // 4. Mapa de bits directo en memoria
                if (e.Data.GetDataPresent(DataFormats.Bitmap))
                {
                    if (e.Data.GetData(DataFormats.Bitmap) is BitmapSource bitmapSource)
                    {
                        using var ms = new MemoryStream();
                        var encoder = new PngBitmapEncoder();
                        encoder.Frames.Add(BitmapFrame.Create(bitmapSource));
                        encoder.Save(ms);
                        LoadImageBytes(ms.ToArray(), "Imagen arrastrada");
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("No se pudo cargar la imagen arrastrada:\n\n" + ex.Message, "Klip", MessageBoxButton.OK, MessageBoxImage.Warning);
                SetStatus("Error al recibir imagen", false);
            }
        }

        // --- Atajos de teclado (Ctrl+V / Ctrl+C) ---
        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.Modifiers == ModifierKeys.Control)
            {
                if (e.Key == Key.V)
                {
                    PasteFromClipboard();
                }
                else if (e.Key == Key.C && (_processedBytes != null || _originalBytes != null))
                {
                    BtnCopy_Click(this, new RoutedEventArgs());
                }
            }
        }

        private void PasteFromClipboard()
        {
            if (Clipboard.ContainsData("PNG"))
            {
                if (Clipboard.GetData("PNG") is MemoryStream pngStream)
                {
                    LoadImageBytes(pngStream.ToArray(), "Portapapeles (PNG)");
                    return;
                }
            }

            if (Clipboard.ContainsImage())
            {
                var bitmapSource = Clipboard.GetImage();
                if (bitmapSource != null)
                {
                    using var ms = new MemoryStream();
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(bitmapSource));
                    encoder.Save(ms);
                    LoadImageBytes(ms.ToArray(), "Portapapeles");
                }
            }
            else if (Clipboard.ContainsFileDropList())
            {
                var files = Clipboard.GetFileDropList();
                if (files.Count > 0 && files[0] != null && File.Exists(files[0]))
                {
                    LoadImageBytes(File.ReadAllBytes(files[0]!), Path.GetFileName(files[0]!));
                }
            }
        }

        // --- Botones de acción ---
        private void BtnOpenFile_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.webp;*.bmp"
            };

            if (dialog.ShowDialog() == true)
            {
                LoadImageBytes(File.ReadAllBytes(dialog.FileName), Path.GetFileName(dialog.FileName));
            }
        }

        private async void BtnRemoveBg_Click(object sender, RoutedEventArgs e)
        {
            if (_bgService == null || _originalBytes == null) return;

            try
            {
                LoadingOverlay.Visibility = Visibility.Visible;
                BtnRemoveBg.IsEnabled = false;
                SetStatus("Procesando recorte en local...", false);

                var result = await _bgService.RemoveBackgroundAsync(_originalBytes);
                _processedBytes = result.ImageBytes;
                DisplayImage(_processedBytes);

                BtnReset.IsEnabled = true;
                SetStatus($"Fondo eliminado · {result.DiagnosticInfo}", true);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al quitar fondo:\n\n" + ex.Message, "Klip", MessageBoxButton.OK, MessageBoxImage.Error);
                SetStatus("Error en el procesamiento", false);
            }
            finally
            {
                LoadingOverlay.Visibility = Visibility.Collapsed;
                BtnRemoveBg.IsEnabled = true;
            }
        }

        private void BtnReset_Click(object sender, RoutedEventArgs e)
        {
            if (_originalBytes == null) return;
            _processedBytes = null;
            DisplayImage(_originalBytes);
            BtnReset.IsEnabled = false;
            SetStatus("Mostrando imagen original", false);
        }

        private async void BtnCopy_Click(object sender, RoutedEventArgs e)
        {
            byte[]? targetBytes = _processedBytes ?? _originalBytes;
            if (targetBytes == null) return;

            // 1. Decodificar imagen y convertir a Pbgra32 para respetar transparencia
            using var ms = new MemoryStream(targetBytes);
            var decoder = BitmapDecoder.Create(ms, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            var transparentBitmap = new FormatConvertedBitmap(decoder.Frames[0], System.Windows.Media.PixelFormats.Pbgra32, null, 0);
            transparentBitmap.Freeze();

            // 2. Crear respaldo sobre fondo blanco para apps que ignoran transparencia (WhatsApp, Paint, etc.)
            var visual = new System.Windows.Media.DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(System.Windows.Media.Brushes.White, null, new Rect(0, 0, transparentBitmap.PixelWidth, transparentBitmap.PixelHeight));
                dc.DrawImage(transparentBitmap, new Rect(0, 0, transparentBitmap.PixelWidth, transparentBitmap.PixelHeight));
            }
            var whiteBgBitmap = new RenderTargetBitmap(transparentBitmap.PixelWidth, transparentBitmap.PixelHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            whiteBgBitmap.Render(visual);
            whiteBgBitmap.Freeze();

            // 3. Guardar ambos formatos en el portapapeles de Windows
            var dataObject = new DataObject();
            dataObject.SetData("PNG", new MemoryStream(targetBytes), false);
            dataObject.SetImage(whiteBgBitmap);
            Clipboard.SetDataObject(dataObject, true);

            SetStatus("Guardado en el portapapeles", true);
            await ShowClipboardToastAsync();
        }

        private async Task ShowClipboardToastAsync()
        {
            _toastCts?.Cancel();
            _toastCts = new CancellationTokenSource();
            var token = _toastCts.Token;

            ClipboardToast.Visibility = Visibility.Visible;
            try
            {
                await Task.Delay(2200, token);
                ClipboardToast.Visibility = Visibility.Collapsed;
            }
            catch (TaskCanceledException)
            {
                // Se reinició el temporizador por un nuevo copiado
            }
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            byte[]? targetBytes = _processedBytes ?? _originalBytes;
            if (targetBytes == null) return;

            var dialog = new SaveFileDialog
            {
                Filter = "Imagen PNG|*.png",
                FileName = "klip_recorte.png"
            };

            if (dialog.ShowDialog() == true)
            {
                File.WriteAllBytes(dialog.FileName, targetBytes);
                SetStatus($"Guardado en: {Path.GetFileName(dialog.FileName)}", true);
            }
        }

        private void Window_Closed(object? sender, EventArgs e)
        {
            _bgService?.Dispose();
        }
    }
}