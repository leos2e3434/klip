using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace klick.Services
{
    public class BackgroundRemovalResult
    {
        public byte[] ImageBytes { get; set; } = Array.Empty<byte>();
        public string DiagnosticInfo { get; set; } = string.Empty;
    }

    public class BackgroundRemovalService : IDisposable
    {
        private readonly InferenceSession _session;
        private readonly int _modelSize;
        private readonly bool _isRmbg;

        public BackgroundRemovalService()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string rmbgPath = Path.Combine(baseDir, "Assets", "rmbg14.onnx");
            string u2netPath = Path.Combine(baseDir, "Assets", "u2net.onnx");

            string modelPath;
            if (File.Exists(rmbgPath))
            {
                modelPath = rmbgPath;
                _modelSize = 1024;
                _isRmbg = true;
            }
            else if (File.Exists(u2netPath))
            {
                modelPath = u2netPath;
                _modelSize = 320;
                _isRmbg = false;
            }
            else
            {
                throw new FileNotFoundException("No se encontró rmbg14.onnx ni u2net.onnx en: " + Path.Combine(baseDir, "Assets"));
            }

            _session = new InferenceSession(modelPath);
        }

        public async Task<BackgroundRemovalResult> RemoveBackgroundAsync(byte[] imageBytes)
        {
            return await Task.Run(() =>
            {
                using var loadedImage = Image.Load(imageBytes);
                loadedImage.Mutate(x => x.AutoOrient());
                using var originalImage = loadedImage.CloneAs<Rgba32>();

                int origWidth = originalImage.Width;
                int origHeight = originalImage.Height;

                // 1. Redimensionar a 1024x1024 (RMBG-1.4) o 320x320 (U2-Net)
                using var resized = originalImage.Clone(x => x.Resize(_modelSize, _modelSize, KnownResamplers.Bicubic));

                // 2. Construir Tensor de entrada (1 x 3 x H x W)
                var inputTensor = new DenseTensor<float>(new[] { 1, 3, _modelSize, _modelSize });
                float[] mean = _isRmbg ? new[] { 0.5f, 0.5f, 0.5f } : new[] { 0.485f, 0.456f, 0.406f };
                float[] std = _isRmbg ? new[] { 1.0f, 1.0f, 1.0f } : new[] { 0.229f, 0.224f, 0.225f };

                resized.ProcessPixelRows(accessor =>
                {
                    for (int y = 0; y < _modelSize; y++)
                    {
                        var row = accessor.GetRowSpan(y);
                        for (int x = 0; x < _modelSize; x++)
                        {
                            inputTensor[0, 0, y, x] = ((row[x].R / 255f) - mean[0]) / std[0];
                            inputTensor[0, 1, y, x] = ((row[x].G / 255f) - mean[1]) / std[1];
                            inputTensor[0, 2, y, x] = ((row[x].B / 255f) - mean[2]) / std[2];
                        }
                    }
                });

                // 3. Ejecutar inferencia
                string inputName = _session.InputMetadata.Keys.First();
                var inputs = new[] { NamedOnnxValue.CreateFromTensor(inputName, inputTensor) };
                using var results = _session.Run(inputs);

                // Tomar el primer tensor con forma [1, 1, H, W]
                var outputItem = results.First(r =>
                {
                    var d = r.AsTensor<float>().Dimensions;
                    return d.Length == 4 && d[2] == _modelSize && d[3] == _modelSize;
                });
                var outputTensor = outputItem.AsTensor<float>();

                // 4. Calcular min y max reales
                float min = float.MaxValue, max = float.MinValue;
                for (int y = 0; y < _modelSize; y++)
                {
                    for (int x = 0; x < _modelSize; x++)
                    {
                        float v = outputTensor[0, 0, y, x];
                        if (v < min) min = v;
                        if (v > max) max = v;
                    }
                }

                // Si los logits vienen crudos (fuera de [-0.2, 1.2]), aplicar Sigmoide
                bool needsSigmoid = min < -0.2f || max > 1.2f;
                if (needsSigmoid)
                {
                    min = 1f / (1f + MathF.Exp(-min));
                    max = 1f / (1f + MathF.Exp(-max));
                }
                float range = (max - min) > 0.0001f ? (max - min) : 1f;

                // 5. Construir máscara en escala de grises
                using var maskImage = new Image<L8>(_modelSize, _modelSize);
                int transparentPixels = 0;

                maskImage.ProcessPixelRows(accessor =>
                {
                    for (int y = 0; y < _modelSize; y++)
                    {
                        var row = accessor.GetRowSpan(y);
                        for (int x = 0; x < _modelSize; x++)
                        {
                            float v = outputTensor[0, 0, y, x];
                            if (needsSigmoid) v = 1f / (1f + MathF.Exp(-v));

                            float norm = Math.Clamp((v - min) / range, 0f, 1f);
                            if (norm < 0.05f) norm = 0f;

                            byte alpha = (byte)(norm * 255f);
                            if (alpha < 128) transparentPixels++;
                            row[x] = new L8(alpha);
                        }
                    }
                });

                // 6. Escalar máscara al tamaño original y aplicarla al canal Alfa
                maskImage.Mutate(x => x.Resize(origWidth, origHeight, KnownResamplers.Bicubic));

                originalImage.ProcessPixelRows(maskImage, (imgAccessor, maskAccessor) =>
                {
                    for (int y = 0; y < origHeight; y++)
                    {
                        var imgRow = imgAccessor.GetRowSpan(y);
                        var maskRow = maskAccessor.GetRowSpan(y);
                        for (int x = 0; x < origWidth; x++)
                        {
                            var p = imgRow[x];
                            p.A = maskRow[x].PackedValue;
                            imgRow[x] = p;
                        }
                    }
                });

                // 7. FORZAR guardado PNG RGBA de 32 bits con canal Alfa explícito
                using var ms = new MemoryStream();
                var pngEncoder = new PngEncoder
                {
                    ColorType = PngColorType.RgbWithAlpha,
                    BitDepth = PngBitDepth.Bit8
                };
                originalImage.Save(ms, pngEncoder);

                float transparencyPct = (transparentPixels * 100f) / (_modelSize * _modelSize);

                return new BackgroundRemovalResult
                {
                    ImageBytes = ms.ToArray(),
                    DiagnosticInfo = $"{(_isRmbg ? "RMBG-1.4" : "U2-Net")} · Fondo eliminado: {transparencyPct:F0}%"
                };
            });
        }

        public void Dispose()
        {
            _session?.Dispose();
        }
    }
}