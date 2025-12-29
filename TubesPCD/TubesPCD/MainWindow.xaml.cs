using Microsoft.VisualBasic;
using Microsoft.Win32;
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace TubesPCD
{
    public partial class MainWindow : Window
    {
        private string currentFilePath = string.Empty;
        private BitmapImage? originalBitmap = null;

        public MainWindow()
        {
            InitializeComponent();      // duluan
            SetControlsEnabled(false);
        }

        private void BtnClick_PilihFile(object sender, RoutedEventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Filter = "Image files (*.jpg, *.jpeg, *.png, *.bmp)|*.jpg;*.jpeg;*.png;*.bmp|All files (*.*)|*.*"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                string filePath = openFileDialog.FileName;
                currentFilePath = filePath;

                try
                {
                    BitmapImage bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read))
                    {
                        bitmap.StreamSource = fs;
                        bitmap.CacheOption = BitmapCacheOption.OnLoad;
                        bitmap.EndInit();
                    }

                    originalBitmap = bitmap.Clone();
                    SetControlsEnabled(true);

                    //sliderZoom.ValueChanged -= SliderZoom_ValueChanged; // Unsubscribe sementara
                    //sliderZoom.Value = 100;
                    //sliderZoom.ValueChanged += SliderZoom_ValueChanged; // Subscribe lagi

                    ImageDisplayArea.Source = originalBitmap;
                    ImageDisplayArea.RenderTransform = Transform.Identity;

                    PlaceholderPanel.Visibility = Visibility.Collapsed;
                    sliderZoom.IsEnabled = true;

                    UpdateImageInfo(filePath, originalBitmap);

                    if (PlaceholderPanel != null)
                    {
                        PlaceholderPanel.Visibility = Visibility.Collapsed;
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Gagal memuat gambar: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    ResetAppUI();
                }
            }
        }

        private void ApplyKernel(double[,] kernel)
        {
            if (originalBitmap == null) return;

            FormatConvertedBitmap srcBmp =
                new FormatConvertedBitmap(originalBitmap, PixelFormats.Bgr32, null, 0);

            int width = srcBmp.PixelWidth;
            int height = srcBmp.PixelHeight;
            int stride = width * 4;

            byte[] src = new byte[height * stride];
            byte[] dst = new byte[height * stride];

            srcBmp.CopyPixels(src, stride, 0);

            int kSize = 3;
            int kOffset = 1;

            for (int y = kOffset; y < height - kOffset; y++)
            {
                for (int x = kOffset; x < width - kOffset; x++)
                {
                    double sumB = 0, sumG = 0, sumR = 0;

                    for (int ky = -kOffset; ky <= kOffset; ky++)
                    {
                        for (int kx = -kOffset; kx <= kOffset; kx++)
                        {
                            int px = x + kx;
                            int py = y + ky;
                            int index = (py * stride) + (px * 4);

                            double k = kernel[ky + kOffset, kx + kOffset];

                            sumB += src[index] * k;
                            sumG += src[index + 1] * k;
                            sumR += src[index + 2] * k;
                        }
                    }

                    int dstIndex = (y * stride) + (x * 4);

                    dst[dstIndex] = (byte)Math.Clamp(sumB, 0, 255);
                    dst[dstIndex + 1] = (byte)Math.Clamp(sumG, 0, 255);
                    dst[dstIndex + 2] = (byte)Math.Clamp(sumR, 0, 255);
                    dst[dstIndex + 3] = 255;
                }
            }

            BitmapSource result = BitmapSource.Create(
                width, height,
                srcBmp.DpiX, srcBmp.DpiY,
                PixelFormats.Bgr32, null,
                dst, stride);

            tampil_hasil(result);
        }

        // spesifik untuk edge detection
        private void ApplyEdgeDetection(double[,] kx, double[,] ky)
        {
            if (originalBitmap == null) return;

            FormatConvertedBitmap srcBmp =
                new FormatConvertedBitmap(originalBitmap, PixelFormats.Bgr32, null, 0);

            int width = srcBmp.PixelWidth;
            int height = srcBmp.PixelHeight;
            int stride = width * 4;

            byte[] src = new byte[height * stride];
            byte[] dst = new byte[height * stride];
            srcBmp.CopyPixels(src, stride, 0);

            int kSize = kx.GetLength(0);
            int kOffset = kSize / 2;

            for (int y = kOffset; y < height - kOffset; y++)
            {
                for (int x = kOffset; x < width - kOffset; x++)
                {
                    double gx = 0, gy = 0;

                    for (int ky2 = -kOffset; ky2 <= kOffset; ky2++)
                    {
                        for (int kx2 = -kOffset; kx2 <= kOffset; kx2++)
                        {
                            int px = x + kx2;
                            int py = y + ky2;
                            int idx = (py * stride) + (px * 4);

                            byte gray = (byte)(src[idx] * 0.114 +
                                               src[idx + 1] * 0.587 +
                                               src[idx + 2] * 0.299);

                            gx += gray * kx[ky2 + kOffset, kx2 + kOffset];
                            gy += gray * ky[ky2 + kOffset, kx2 + kOffset];
                        }
                    }

                    int magnitude = (int)Math.Sqrt(gx * gx + gy * gy);
                    magnitude = Math.Clamp(magnitude, 0, 255);

                    int outIdx = (y * stride) + (x * 4);
                    dst[outIdx] = dst[outIdx + 1] = dst[outIdx + 2] = (byte)magnitude;
                    dst[outIdx + 3] = 255;
                }
            }

            BitmapSource result = BitmapSource.Create(
                width, height,
                srcBmp.DpiX, srcBmp.DpiY,
                PixelFormats.Bgr32, null,
                dst, stride);

            tampil_hasil(result);
        }



        private void ApplyKernelSharpness()
        {
            double[,] kernel =
            {
                {  0, -1,  0 },
                { -1,  5, -1 },
                {  0, -1,  0 }
            };

            ApplyKernel(kernel);
        }

        private void ApplyKernelBlur()
        {
            double v = 1.0 / 9.0;
            double[,] kernel =
            {
                { v, v, v },
                { v, v, v },
                { v, v, v }
            };

            ApplyKernel(kernel);
        }

        private void ApplyKernelVisual()
        {
            double[,] kernel =
            {
                { -2, -1, 0 },
                {  -1,  1,  1 },
                {  0,  1,  2 }
            };

            ApplyKernel(kernel);
        }

        private void ApplyKernelContrast()
        {
            double[,] kernel =
            {
                { -1, -1, -1 },
                { -1,  9, -1 },
                { -1, -1, -1 }
            };

            ApplyKernel(kernel);
        }


        private void ApplyKernelSmoothing()
        {
            double[,] kernel =
            {
                { 1.0/16, 2.0/16, 1.0/16 },
                { 2.0/16, 4.0/16, 2.0/16 },
                { 1.0/16, 2.0/16, 1.0/16 }
            };

            ApplyKernel(kernel);
        }

        private void ApplyKernelRoberts()
        {
            if (originalBitmap == null) return;

            FormatConvertedBitmap srcBmp =
                new FormatConvertedBitmap(originalBitmap, PixelFormats.Bgr32, null, 0);

            int width = srcBmp.PixelWidth;
            int height = srcBmp.PixelHeight;
            int stride = width * 4;

            byte[] src = new byte[height * stride];
            byte[] dst = new byte[height * stride];
            srcBmp.CopyPixels(src, stride, 0);

            for (int y = 0; y < height - 1; y++)
            {
                for (int x = 0; x < width - 1; x++)
                {
                    int i = (y * stride) + (x * 4);
                    int iX = ((y + 1) * stride) + ((x + 1) * 4);
                    int iY = ((y + 1) * stride) + (x * 4);

                    byte g1 = (byte)(0.299 * src[i + 2] + 0.587 * src[i + 1] + 0.114 * src[i]);
                    byte g2 = (byte)(0.299 * src[iX + 2] + 0.587 * src[iX + 1] + 0.114 * src[iX]);
                    byte g3 = (byte)(0.299 * src[iY + 2] + 0.587 * src[iY + 1] + 0.114 * src[iY]);

                    int gx = g1 - g2;
                    int gy = g3 - g2;

                    int mag = Math.Clamp((int)Math.Sqrt(gx * gx + gy * gy), 0, 255);

                    dst[i] = dst[i + 1] = dst[i + 2] = (byte)mag;
                    dst[i + 3] = 255;
                }
            }

            BitmapSource result = BitmapSource.Create(
                width, height,
                srcBmp.DpiX, srcBmp.DpiY,
                PixelFormats.Bgr32, null,
                dst, stride);

            tampil_hasil(result);
        }

        private void ApplyKernelPrewitt()
        {
            double[,] kx =
            {
                { -1, 0, 1 },
                { -1, 0, 1 },
                { -1, 0, 1 }
            };

                    double[,] ky =
                    {
                { -1,-1,-1 },
                {  0, 0, 0 },
                {  1, 1, 1 }
            };

            ApplyEdgeDetection(kx, ky);
        }

        private void ApplyKernelSobel()
        {
            double[,] kx =
            {
                { -1, 0, 1 },
                { -2, 0, 2 },
                { -1, 0, 1 }
            };

                    double[,] ky =
                    {
                { -1,-2,-1 },
                {  0, 0, 0 },
                {  1, 2, 1 }
            };

            ApplyEdgeDetection(kx, ky);
        }

        private void ApplyKernelCanny()
        {
            // Gaussian smoothing
            ApplyKernelSmoothing();

            // Sobel gradient
            ApplyKernelSobel();

            // Threshold sederhana
            ApplyKernelEdgeThreshold(100);
        }

        private void ApplyKernelEdgeThreshold(int threshold)
        {
            if (ImageDisplayArea.Source is not BitmapSource srcBmp) return;

            int width = srcBmp.PixelWidth;
            int height = srcBmp.PixelHeight;
            int stride = width * 4;

            byte[] src = new byte[height * stride];
            byte[] dst = new byte[height * stride];
            srcBmp.CopyPixels(src, stride, 0);

            for (int i = 0; i < src.Length; i += 4)
            {
                byte val = src[i];
                byte outVal = (val >= threshold) ? (byte)255 : (byte)0;

                dst[i] = dst[i + 1] = dst[i + 2] = outVal;
                dst[i + 3] = 255;
            }

            BitmapSource result = BitmapSource.Create(
                width, height,
                srcBmp.DpiX, srcBmp.DpiY,
                PixelFormats.Bgr32, null,
                dst, stride);

            tampil_hasil(result);
        }


        private void BtnClick_KernelSharpness(object sender, RoutedEventArgs e)
        {
            ApplyKernelSharpness();
        }

        private void BtnClick_KernelBlur(object sender, RoutedEventArgs e)
        {
            ApplyKernelBlur();
        }

        private void BtnClick_KernelVisual(object sender, RoutedEventArgs e)
        {
            ApplyKernelVisual();
        }

        private void BtnClick_KernelSmoothing(object sender, RoutedEventArgs e)
        {
            ApplyKernelSmoothing();
        }

        private void BtnClick_KernelContrast(object sender, RoutedEventArgs e)
        {
            ApplyKernelContrast();
        }
        private void BtnClick_KernelRobert(object sender, RoutedEventArgs e)
        {
            ApplyKernelRoberts();
        }

        private void BtnClick_KernelPrewitt(object sender, RoutedEventArgs e)
        {
            ApplyKernelPrewitt();
        }

        private void BtnClick_KernelSobel(object sender, RoutedEventArgs e)
        {
            ApplyKernelSobel();
        }

        private void BtnClick_KernelCanny(object sender, RoutedEventArgs e)
        {
            ApplyKernelCanny();
        }


        private void ApplyPewarnaanSemu()
        {
            if (originalBitmap == null) return;

            FormatConvertedBitmap srcBmp =
                new FormatConvertedBitmap(originalBitmap, PixelFormats.Bgr32, null, 0);

            int width = srcBmp.PixelWidth;
            int height = srcBmp.PixelHeight;
            int stride = width * 4;

            byte[] src = new byte[height * stride];
            byte[] dst = new byte[height * stride];
            srcBmp.CopyPixels(src, stride, 0);

            for (int i = 0; i < src.Length; i += 4)
            {
                // Grayscale
                byte gray = (byte)(
                    0.299 * src[i + 2] +
                    0.587 * src[i + 1] +
                    0.114 * src[i]
                );

                // Pseudo-color mapping
                GetPewarnaanSemu(gray, out byte r, out byte g, out byte b);

                dst[i] = b;
                dst[i + 1] = g;
                dst[i + 2] = r;
                dst[i + 3] = 255;
            }

            BitmapSource result = BitmapSource.Create(
                width, height,
                srcBmp.DpiX, srcBmp.DpiY,
                PixelFormats.Bgr32, null,
                dst, stride);

            tampil_hasil(result);
        }

        private void GetPewarnaanSemu(byte intensity, out byte r, out byte g, out byte b)
        {
            // Skema: Biru → Hijau → Merah
            if (intensity < 85)
            {
                r = 0;
                g = (byte)(intensity * 3);
                b = 255;
            }
            else if (intensity < 170)
            {
                r = (byte)((intensity - 85) * 3);
                g = 255;
                b = (byte)(255 - (intensity - 85) * 3);
            }
            else
            {
                r = 255;
                g = (byte)(255 - (intensity - 170) * 3);
                b = 0;
            }
        }

        private void BtnClick_PewarnaanSemu(object sender, RoutedEventArgs e)
        {
            ApplyPewarnaanSemu();
        }

        private void ApplyLinearStretch()
        {
            if (originalBitmap == null) return;

            FormatConvertedBitmap srcBmp =
                new FormatConvertedBitmap(originalBitmap, PixelFormats.Bgr32, null, 0);

            int width = srcBmp.PixelWidth;
            int height = srcBmp.PixelHeight;
            int stride = width * 4;

            byte[] src = new byte[height * stride];
            byte[] dst = new byte[height * stride];
            srcBmp.CopyPixels(src, stride, 0);

            byte min = 255;
            byte max = 0;

            for (int i = 0; i < src.Length; i += 4)
            {
                byte gray = (byte)(
                    0.299 * src[i + 2] +
                    0.587 * src[i + 1] +
                    0.114 * src[i]
                );

                if (gray < min) min = gray;
                if (gray > max) max = gray;
            }

            if (max == min) return; 

            // Linear stretching
            for (int i = 0; i < src.Length; i += 4)
            {
                for (int c = 0; c < 3; c++)
                {
                    int val = (src[i + c] - min) * 255 / (max - min);
                    val = Math.Clamp(val, 0, 255);
                    dst[i + c] = (byte)val;
                }
                dst[i + 3] = 255;
            }

            BitmapSource result = BitmapSource.Create(
                width, height,
                srcBmp.DpiX, srcBmp.DpiY,
                PixelFormats.Bgr32, null,
                dst, stride);

            tampil_hasil(result);
        }

        private void BtnClick_LinearStretch(object sender, RoutedEventArgs e)
        {
            ApplyLinearStretch();
        }

        private void ApplyImageSlicing(byte targetIntensity, byte tolerance, bool keepBackground)
        {
            if (originalBitmap == null) return;

            FormatConvertedBitmap srcBmp =
                new FormatConvertedBitmap(originalBitmap, PixelFormats.Bgr32, null, 0);

            int width = srcBmp.PixelWidth;
            int height = srcBmp.PixelHeight;
            int stride = width * 4;

            byte[] src = new byte[height * stride];
            byte[] dst = new byte[height * stride];
            srcBmp.CopyPixels(src, stride, 0);

            int min = targetIntensity - tolerance;
            int max = targetIntensity + tolerance;

            min = Math.Max(min, 0);
            max = Math.Min(max, 255);

            for (int i = 0; i < src.Length; i += 4)
            {
                byte gray = (byte)(
                    0.299 * src[i + 2] +
                    0.587 * src[i + 1] +
                    0.114 * src[i]
                );

                bool inRange = (gray >= min && gray <= max);

                byte output = inRange ? (byte)255 : (keepBackground ? gray : (byte)0);

                dst[i] = output;
                dst[i + 1] = output;
                dst[i + 2] = output;
                dst[i + 3] = 255;
            }

            BitmapSource result = BitmapSource.Create(
                width, height,
                srcBmp.DpiX, srcBmp.DpiY,
                PixelFormats.Bgr32, null,
                dst, stride);

            tampil_hasil(result);
        }

        private void SliderImageSlicing_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (originalBitmap == null) return;

            byte target = (byte)sliderImageSlicingTarget.Value;
            byte tolerance = (byte)sliderImageSlicingToleransi.Value;

            ApplyImageSlicing(target, tolerance, true);
        }






        private void BtnClick_Reset(object sender, RoutedEventArgs e)
        {
            if (originalBitmap != null)
            {
                ImageDisplayArea.Source = originalBitmap.Clone();
                sliderPencerahan.Value = 0;


                if (Btn_ToggleEditMenu != null)
                {
                    Btn_ToggleEditMenu.IsChecked = false;
                }


                MessageBox.Show("Gambar berhasil direset ke original.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void BtnClick_HistogramToggle(object sender, RoutedEventArgs e)
        {
            if (HistogramOptionsPanel == null || Btn_HistogramToggle == null)
                return;

            if (HistogramOptionsPanel.Visibility == Visibility.Visible)
            {
                HistogramOptionsPanel.Visibility = Visibility.Collapsed;
                Btn_HistogramToggle.Content = "📊 Histogram";
            }
            else
            {
                HistogramOptionsPanel.Visibility = Visibility.Visible;
                Btn_HistogramToggle.Content = "❌ Tutup Histogram";
            }
        }

        private void BtnClick_HistogramEqualization(object sender, RoutedEventArgs e)
        {
            BitmapSource? bitmapSource = originalBitmap; // atau ImageDisplayArea.Source
            if (bitmapSource == null)
            {
                MessageBox.Show("Tidak ada gambar yang dimuat.", "Warning",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                // Paksa ke Bgr32
                FormatConvertedBitmap formattedBitmap =
                    new FormatConvertedBitmap(bitmapSource, PixelFormats.Bgr32, null, 0);

                int width = formattedBitmap.PixelWidth;
                int height = formattedBitmap.PixelHeight;
                int stride = width * 4;
                byte[] pixels = new byte[height * stride];
                formattedBitmap.CopyPixels(pixels, stride, 0);

                int[] hist = new int[256];

                // Hitung histogram grayscale (luminosity)
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    byte b = pixels[i];
                    byte g = pixels[i + 1];
                    byte r = pixels[i + 2];

                    int gray = (int)(r * 0.299 + g * 0.587 + b * 0.114);
                    hist[gray]++;
                }

                // Hitung CDF
                int total = width * height;
                int[] cdf = new int[256];
                int cum = 0;
                for (int i = 0; i < 256; i++)
                {
                    cum += hist[i];
                    cdf[i] = cum;
                }

                // Cari cdf_min (nilai CDF pertama yang > 0)
                int cdfMin = 0;
                for (int i = 0; i < 256; i++)
                {
                    if (cdf[i] > 0)
                    {
                        cdfMin = cdf[i];
                        break;
                    }
                }

                // Buat LUT equalization
                byte[] lut = new byte[256];
                for (int i = 0; i < 256; i++)
                {
                    if (cdf[i] == 0)
                    {
                        lut[i] = 0;
                    }
                    else
                    {
                        double val = (double)(cdf[i] - cdfMin) / (total - cdfMin) * 255.0;
                        lut[i] = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(val)));
                    }
                }

                // Terapkan LUT ke setiap piksel (output grayscale)
                byte[] resultPixels = new byte[height * stride];
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    byte b = pixels[i];
                    byte g = pixels[i + 1];
                    byte r = pixels[i + 2];
                    byte a = pixels[i + 3];

                    int gray = (int)(r * 0.299 + g * 0.587 + b * 0.114);
                    byte eq = lut[gray];

                    resultPixels[i] = eq; // B
                    resultPixels[i + 1] = eq; // G
                    resultPixels[i + 2] = eq; // R
                    resultPixels[i + 3] = a;  // A
                }

                BitmapSource newImage = BitmapSource.Create(
                    width, height,
                    formattedBitmap.DpiX, formattedBitmap.DpiY,
                    PixelFormats.Bgr32, null,
                    resultPixels, stride);

                tampil_hasil(newImage);
                MessageBox.Show("Histogram equalization berhasil diterapkan.",
                                "Sukses", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Gagal melakukan histogram equalization: {ex.Message}",
                                "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void SetControlsEnabled(bool isEnabled)
        {
            if (Btn_SimpanTxt != null) Btn_SimpanTxt.IsEnabled = isEnabled;
            if (Btn_SimpanGambar != null) Btn_SimpanGambar.IsEnabled = isEnabled;
            if (Btn_Reset != null) Btn_Reset.IsEnabled = isEnabled;

            if (Btn_HistogramToggle != null) Btn_HistogramToggle.IsEnabled = isEnabled;
            if (Btn_HistogramRGB != null) Btn_HistogramRGB.IsEnabled = isEnabled;
            if (Btn_HistogramEqualization != null) Btn_HistogramEqualization.IsEnabled = isEnabled;

            if (Btn_Negatif != null) Btn_Negatif.IsEnabled = isEnabled;
            if (Btn_Treshold != null) Btn_Treshold.IsEnabled = isEnabled;

            // --- KONTROL PANEL KANAN ---
            if (sliderPencerahan != null) sliderPencerahan.IsEnabled = isEnabled;
            if (sliderZoom != null) sliderZoom.IsEnabled = isEnabled;

            if (Btn_ToggleEditMenu != null) Btn_ToggleEditMenu.IsEnabled = isEnabled;
            if (Btn_ToggleArithmetic != null) Btn_ToggleArithmetic.IsEnabled = isEnabled;
            if (Btn_ToggleGeometric != null) Btn_ToggleGeometric.IsEnabled = isEnabled;

            if (Btn_KanalRed != null) Btn_KanalRed.IsEnabled = isEnabled;
            if (Btn_KanalGreen != null) Btn_KanalGreen.IsEnabled = isEnabled;
            if (Btn_KanalBlue != null) Btn_KanalBlue.IsEnabled = isEnabled;
            if (Btn_GrayscaleRataRata != null) Btn_GrayscaleRataRata.IsEnabled = isEnabled;
            if (Btn_ResetView != null) Btn_ResetView.IsEnabled = isEnabled;

            // Menu Aritmatika
            if (Menu_AddImage != null) Menu_AddImage.IsEnabled = isEnabled;
            if (Menu_SubtractImage != null) Menu_SubtractImage.IsEnabled = isEnabled;
            if (Menu_MultiplyImage != null) Menu_MultiplyImage.IsEnabled = isEnabled;
            if (Menu_DivideImage != null) Menu_DivideImage.IsEnabled = isEnabled;

            // Menu Geometris
            if (Menu_Rotate90 != null) Menu_Rotate90.IsEnabled = isEnabled;
            if (Menu_Rotate180 != null) Menu_Rotate180.IsEnabled = isEnabled;
            if (Menu_Rotate270 != null) Menu_Rotate270.IsEnabled = isEnabled;
            if (Menu_Translation != null) Menu_Translation.IsEnabled = isEnabled;
            if (Menu_Distortion != null) Menu_Distortion.IsEnabled = isEnabled;

            if (sliderImageSlicingTarget != null) sliderImageSlicingTarget.IsEnabled = isEnabled;
            if (sliderImageSlicingToleransi != null) sliderImageSlicingToleransi.IsEnabled = isEnabled;

        }

        private void ResetAppUI()
        {
            currentFilePath = string.Empty;
            originalBitmap = null;
            ImageDisplayArea.Source = null;

            if (PlaceholderPanel != null)
                PlaceholderPanel.Visibility = Visibility.Visible;

            if (EditOptionsPanel != null)
                EditOptionsPanel.Visibility = Visibility.Collapsed;

            if (Btn_ToggleEditMenu != null)
                Btn_ToggleEditMenu.IsChecked = false;

            if (HistogramOptionsPanel != null)
                HistogramOptionsPanel.Visibility = Visibility.Collapsed;
            if (Btn_HistogramToggle != null)
                Btn_HistogramToggle.Content = "📊 Histogram";

            ResetImageInfo();
            SetControlsEnabled(false);
        }


        private void UpdateImageInfo(string filePath, BitmapImage bitmap)
        {
            try
            {
                // Update dimensi
                Txt_Dimensions.Text = $"{bitmap.PixelWidth} x {bitmap.PixelHeight} px";

                // Update ukuran file
                FileInfo fileInfo = new FileInfo(filePath);
                double fileSizeKB = fileInfo.Length / 1024.0;
                double fileSizeMB = fileSizeKB / 1024.0;

                Txt_FileSize.Text = (fileSizeMB >= 1) ? $"{fileSizeMB:F2} MB" : $"{fileSizeKB:F2} KB";

                // Update format
                string extension = System.IO.Path.GetExtension(filePath).ToUpper().TrimStart('.');
                Txt_Format.Text = extension;
           

            }
            catch (Exception)
            {
                ResetImageInfo();
            }
        }

        private void ResetImageInfo()
        {
            Txt_Dimensions.Text = "- x -";
            Txt_FileSize.Text = "- KB";
            Txt_Format.Text = "-";
        }
        private void BtnClick_KanalWarna(object sender, RoutedEventArgs e)
        {
            Button? button = sender as Button;
            if (button == null) return;

            BitmapSource? bitmapSource = originalBitmap; // Selalu gunakan original bitmap
            if (bitmapSource == null) return;

            try
            {
                // Konversi ke Bgr32
                FormatConvertedBitmap formattedBitmap = new FormatConvertedBitmap(bitmapSource, PixelFormats.Bgr32, null, 0);
                int width = formattedBitmap.PixelWidth;
                int height = formattedBitmap.PixelHeight;
                int stride = width * 4;
                byte[] pixels = new byte[height * stride];
                formattedBitmap.CopyPixels(pixels, stride, 0);

                byte[] resultPixels = new byte[height * stride];

                int channelIndex = -1; // 0=Blue, 1=Green, 2=Red
                string buttonName = button.Name;

                if (buttonName == "Btn_KanalRed") channelIndex = 2;
                else if (buttonName == "Btn_KanalGreen") channelIndex = 1;
                else if (buttonName == "Btn_KanalBlue") channelIndex = 0;
                else return;

                for (int i = 0; i < pixels.Length; i += 4)
                {
                    byte value = pixels[i + channelIndex]; // Ambil nilai kanal yang diinginkan
                    byte alpha = pixels[i + 3];

                    resultPixels[i] = (channelIndex == 0) ? value : (byte)0; // Blue
                    resultPixels[i + 1] = (channelIndex == 1) ? value : (byte)0; // Green
                    resultPixels[i + 2] = (channelIndex == 2) ? value : (byte)0; // Red
                    resultPixels[i + 3] = alpha; // Jaga alpha
                }

                BitmapSource newImage = BitmapSource.Create(width, height,
                    formattedBitmap.DpiX, formattedBitmap.DpiY,
                    PixelFormats.Bgr32, null, resultPixels, stride);

                tampil_hasil(newImage);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Gagal memproses kanal warna: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnClick_GrayscaleRataRata(object sender, RoutedEventArgs e)
        {
            BitmapSource? bitmapSource = originalBitmap; // Selalu gunakan original bitmap
            if (bitmapSource == null) return;

            try
            {
                // Konversi ke Bgr32
                FormatConvertedBitmap formattedBitmap = new FormatConvertedBitmap(bitmapSource, PixelFormats.Bgr32, null, 0);
                int width = formattedBitmap.PixelWidth;
                int height = formattedBitmap.PixelHeight;
                int stride = width * 4;
                byte[] pixels = new byte[height * stride];
                formattedBitmap.CopyPixels(pixels, stride, 0);

                byte[] resultPixels = new byte[height * stride];

                for (int i = 0; i < pixels.Length; i += 4)
                {
                    byte blue = pixels[i];
                    byte green = pixels[i + 1];
                    byte red = pixels[i + 2];
                    byte alpha = pixels[i + 3];

                    // Rumus grayscale rata-rata: (R + G + B) / 3
                    int avg = (red + green + blue) / 3;
                    byte grayValue = (byte)avg;

                    // Setel piksel hasil
                    resultPixels[i] = grayValue;      // Blue
                    resultPixels[i + 1] = grayValue;  // Green
                    resultPixels[i + 2] = grayValue;  // Red
                    resultPixels[i + 3] = alpha;        // Jaga alpha
                }

                // Buat gambar baru
                BitmapSource newImage = BitmapSource.Create(width, height,
                    formattedBitmap.DpiX, formattedBitmap.DpiY,
                    PixelFormats.Bgr32, null, resultPixels, stride);

                // Tampilkan hasil
                tampil_hasil(newImage);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Gagal menerapkan filter Grayscale: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnClick_Treshold(object sender, RoutedEventArgs e)
        {
            BitmapSource? bitmapSource = originalBitmap; // Selalu gunakan original bitmap
            if (bitmapSource == null) return;

            try
            {
                // Konversi ke Bgr32
                FormatConvertedBitmap formattedBitmap = new FormatConvertedBitmap(bitmapSource, PixelFormats.Bgr32, null, 0);
                int width = formattedBitmap.PixelWidth;
                int height = formattedBitmap.PixelHeight;
                int stride = width * 4;
                byte[] pixels = new byte[height * stride];
                formattedBitmap.CopyPixels(pixels, stride, 0);

                byte[] resultPixels = new byte[height * stride];
                int threshold = 128; // Nilai ambang batas (default)

                for (int i = 0; i < pixels.Length; i += 4)
                {
                    byte blue = pixels[i];
                    byte green = pixels[i + 1];
                    byte red = pixels[i + 2];
                    byte alpha = pixels[i + 3];

                    // Rumus grayscale (luminosity method)
                    int gray = (int)(red * 0.299 + green * 0.587 + blue * 0.114);

                    // Terapkan threshold (biner)
                    byte binaryValue = (gray > threshold) ? (byte)255 : (byte)0; // 255 (putih) atau 0 (hitam)

                    resultPixels[i] = binaryValue;      // Blue
                    resultPixels[i + 1] = binaryValue;  // Green
                    resultPixels[i + 2] = binaryValue;  // Red
                    resultPixels[i + 3] = alpha;        // Jaga alpha
                }

                // Buat gambar baru
                BitmapSource newImage = BitmapSource.Create(width, height,
                    formattedBitmap.DpiX, formattedBitmap.DpiY,
                    PixelFormats.Bgr32, null, resultPixels, stride);

                // Tampilkan hasil
                tampil_hasil(newImage);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Gagal menerapkan filter Biner: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void tampil_hasil(BitmapSource newImage)
        {
            ImageDisplayArea.Source = newImage;
        }

        private void BtnClick_Negatif(object sender, RoutedEventArgs e)
        {
            BitmapSource? bitmapSource = originalBitmap; // Selalu gunakan original bitmap
            if (bitmapSource == null) return;

            try
            {
                // Konversi ke Bgr32
                FormatConvertedBitmap formattedBitmap = new FormatConvertedBitmap(bitmapSource, PixelFormats.Bgr32, null, 0);
                int width = formattedBitmap.PixelWidth;
                int height = formattedBitmap.PixelHeight;
                int stride = width * 4;
                byte[] pixels = new byte[height * stride];
                formattedBitmap.CopyPixels(pixels, stride, 0);

                byte[] resultPixels = new byte[height * stride];

                for (int i = 0; i < pixels.Length; i += 4)
                {
                    byte blue = pixels[i];
                    byte green = pixels[i + 1];
                    byte red = pixels[i + 2];
                    byte alpha = pixels[i + 3];

                    // Langkah A: Ubah ke gray (luminosity method)
                    int gray = (int)(red * 0.299 + green * 0.587 + blue * 0.114);

                    // Langkah B: Negatifkan nilai gray (255 - gray)
                    byte newGray = (byte)(255 - gray);

                    resultPixels[i] = newGray;      // Blue
                    resultPixels[i + 1] = newGray;  // Green
                    resultPixels[i + 2] = newGray;  // Red
                    resultPixels[i + 3] = alpha;    // Jaga nilai alpha
                }

                // Buat gambar baru
                BitmapSource newImage = BitmapSource.Create(width, height,
                    formattedBitmap.DpiX, formattedBitmap.DpiY,
                    PixelFormats.Bgr32, null, resultPixels, stride);

                // Tampilkan hasil
                tampil_hasil(newImage);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Gagal menerapkan filter Negatif: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // Pencerahan (Brightness) - Menggunakan Slider
        private void SliderPencerahan_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            // Pastikan originalBitmap ada dan slider sudah siap
            if (originalBitmap == null || sliderPencerahan == null || !sliderPencerahan.IsEnabled)
            {
                return;
            }

            // Ambil nilai dari slider (-100 hingga 100)
            int brightness = (int)sliderPencerahan.Value;

            // Gunakan originalBitmap sebagai sumber
            BitmapSource bitmapSource = originalBitmap;

            try
            {
                // Konversi Bgr32
                FormatConvertedBitmap formattedBitmap = new FormatConvertedBitmap(bitmapSource, PixelFormats.Bgr32, null, 0);
                int width = formattedBitmap.PixelWidth;
                int height = formattedBitmap.PixelHeight;
                int stride = width * 4;
                byte[] pixels = new byte[height * stride];
                formattedBitmap.CopyPixels(pixels, stride, 0);

                byte[] resultPixels = new byte[height * stride];

                for (int i = 0; i < pixels.Length; i += 4)
                {
                    // Tambahkan nilai brightness ke setiap komponen warna
                    int newBlue = pixels[i] + brightness;
                    int newGreen = pixels[i + 1] + brightness;
                    int newRed = pixels[i + 2] + brightness;

                    // "Clamping" - Pastikan nilai tetap antara 0 dan 255
                    newBlue = Math.Max(0, Math.Min(255, newBlue));
                    newGreen = Math.Max(0, Math.Min(255, newGreen));
                    newRed = Math.Max(0, Math.Min(255, newRed));

                    resultPixels[i] = (byte)newBlue;
                    resultPixels[i + 1] = (byte)newGreen;
                    resultPixels[i + 2] = (byte)newRed;
                    resultPixels[i + 3] = pixels[i + 3]; // Jaga alpha
                }

                // Buat gambar baru
                BitmapSource newImage = BitmapSource.Create(width, height,
                    formattedBitmap.DpiX, formattedBitmap.DpiY,
                    PixelFormats.Bgr32, null, resultPixels, stride);

                // Tampilkan hasil
                tampil_hasil(newImage);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error pencerahan: {ex.Message}");
            }
        }


        private void BtnClick_GeometricAction(object sender, RoutedEventArgs e)
        {
            if (originalBitmap == null)
            {
                MessageBox.Show("Muat gambar terlebih dahulu.", "Warning",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (sender is not Button btn)
                return;

            string name = btn.Name;
            string label = btn.Content?.ToString() ?? "(tanpa label)";

            switch (name)
            {
                case "Menu_Rotate90":
                    ApplyRotation(90);
                    break;
                case "Menu_Rotate180":
                    ApplyRotation(180);
                    break;
                case "Menu_Rotate270":
                    ApplyRotation(270);
                    break;
                case "Menu_Translation":
                    ApplyTranslation(50, 50);
                    break;
                case "Menu_Distortion":
                    ApplyDistortion();
                    break;
            }
        }


        private void BtnClick_ArithmeticAction(object sender, RoutedEventArgs e)
        {
            if (originalBitmap == null)
            {
                MessageBox.Show("Muat gambar terlebih dahulu.", "Warning",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (sender is not Button btn)
                return;

            string name = btn.Name;
            string label = btn.Content?.ToString() ?? "(tanpa label)";

            switch (name)
            {
                case "Menu_AddImage":
                    ApplyAddition();
                    break;
                case "Menu_SubtractImage":
                    ApplySubtraction();
                    break;
                case "Menu_MultiplyImage":
                    ApplyMultiplication();
                    break;
                case "Menu_DivideImage":
                    ApplyDivision();
                    break;
            }
        }

        private void ApplyDivision()
        {
            if (originalBitmap == null || ImageDisplayArea.Source is not BitmapSource currentBitmap)
                return;

            FormatConvertedBitmap srcA =
                new FormatConvertedBitmap(originalBitmap, PixelFormats.Bgr32, null, 0);
            FormatConvertedBitmap srcB =
                new FormatConvertedBitmap(currentBitmap, PixelFormats.Bgr32, null, 0);

            int w = srcA.PixelWidth;
            int h = srcA.PixelHeight;
            int stride = w * 4;

            byte[] a = new byte[h * stride];
            byte[] b = new byte[h * stride];
            byte[] r = new byte[h * stride];

            srcA.CopyPixels(a, stride, 0);
            srcB.CopyPixels(b, stride, 0);

            for (int i = 0; i < a.Length; i += 4)
            {
                int nb = (b[i] == 0) ? 255 : (a[i] * 255 / b[i]);
                int ng = (b[i + 1] == 0) ? 255 : (a[i + 1] * 255 / b[i + 1]);
                int nr = (b[i + 2] == 0) ? 255 : (a[i + 2] * 255 / b[i + 2]);

                if (nb > 255) nb = 255;
                if (ng > 255) ng = 255;
                if (nr > 255) nr = 255;

                r[i] = (byte)nb;
                r[i + 1] = (byte)ng;
                r[i + 2] = (byte)nr;
                r[i + 3] = 255;
            }

            BitmapSource newImg = BitmapSource.Create(
                w, h,
                srcA.DpiX, srcA.DpiY,
                PixelFormats.Bgr32, null,
                r, stride);

            ImageDisplayArea.Source = newImg;
        }

        private void ApplyMultiplication()
        {
            if (originalBitmap == null || ImageDisplayArea.Source is not BitmapSource currentBitmap)
                return;

            FormatConvertedBitmap srcA =
                new FormatConvertedBitmap(originalBitmap, PixelFormats.Bgr32, null, 0);
            FormatConvertedBitmap srcB =
                new FormatConvertedBitmap(currentBitmap, PixelFormats.Bgr32, null, 0);

            // VALIDASI dimensi
            if (srcA.PixelWidth != srcB.PixelWidth || srcA.PixelHeight != srcB.PixelHeight)
            {
                MessageBox.Show("Dimensi gambar tidak sama. Reset zoom terlebih dahulu.");
                return;
            }

            int w = srcA.PixelWidth;
            int h = srcA.PixelHeight;
            int stride = w * 4;
            byte[] a = new byte[h * stride];
            byte[] b = new byte[h * stride];
            byte[] r = new byte[h * stride];

            srcA.CopyPixels(a, stride, 0);
            srcB.CopyPixels(b, stride, 0);

            for (int i = 0; i < a.Length; i += 4)
            {
                int nb = a[i] * b[i] / 255;
                int ng = a[i + 1] * b[i + 1] / 255;
                int nr = a[i + 2] * b[i + 2] / 255;

                r[i] = (byte)Math.Min(255, nb);
                r[i + 1] = (byte)Math.Min(255, ng);
                r[i + 2] = (byte)Math.Min(255, nr);
                r[i + 3] = 255;
            }

            BitmapSource newImg = BitmapSource.Create(
                w, h,
                srcA.DpiX, srcA.DpiY,
                PixelFormats.Bgr32, null,
                r, stride);

            ImageDisplayArea.Source = newImg;
            ImageDisplayArea.RenderTransform = Transform.Identity;
        }

        private void ApplySubtraction()
        {
            if (originalBitmap == null || ImageDisplayArea.Source is not BitmapSource currentBitmap)
                return;

            // KRUSIAL: Ambil source asli tanpa transform
            BitmapSource actualSource = currentBitmap;

            // Jika ada RenderTransform, abaikan dan ambil source mentah
            if (ImageDisplayArea.RenderTransform != null && ImageDisplayArea.RenderTransform != Transform.Identity)
            {
                // Source sebenarnya ada di ImageDisplayArea.Source sebelum transform
                actualSource = ImageDisplayArea.Source as BitmapSource;
            }

            FormatConvertedBitmap srcA =
                new FormatConvertedBitmap(originalBitmap, PixelFormats.Bgr32, null, 0);
            FormatConvertedBitmap srcB =
                new FormatConvertedBitmap(actualSource, PixelFormats.Bgr32, null, 0);

            // VALIDASI dimensi
            if (srcA.PixelWidth != srcB.PixelWidth || srcA.PixelHeight != srcB.PixelHeight)
            {
                MessageBox.Show("Dimensi gambar tidak sama. Reset zoom terlebih dahulu.");
                return;
            }

            int w = srcA.PixelWidth;
            int h = srcA.PixelHeight;
            int stride = w * 4;
            byte[] a = new byte[h * stride];
            byte[] b = new byte[h * stride];
            byte[] r = new byte[h * stride];

            srcA.CopyPixels(a, stride, 0);
            srcB.CopyPixels(b, stride, 0);

            for (int i = 0; i < a.Length; i += 4)
            {
                int nb = a[i] - b[i];
                int ng = a[i + 1] - b[i + 1];
                int nr = a[i + 2] - b[i + 2];

                r[i] = (byte)Math.Max(0, nb);
                r[i + 1] = (byte)Math.Max(0, ng);
                r[i + 2] = (byte)Math.Max(0, nr);
                r[i + 3] = 255;
            }

            BitmapSource newImg = BitmapSource.Create(
                w, h,
                srcA.DpiX, srcA.DpiY,
                PixelFormats.Bgr32, null,
                r, stride);

            ImageDisplayArea.Source = newImg;
            ImageDisplayArea.RenderTransform = Transform.Identity; // Reset transform
        }


        private void ApplyAddition()
        {
            if (originalBitmap == null || ImageDisplayArea.Source is not BitmapSource currentBitmap) return;

            FormatConvertedBitmap srcA =
                new FormatConvertedBitmap(originalBitmap, PixelFormats.Bgr32, null, 0);

            FormatConvertedBitmap srcB =
                new FormatConvertedBitmap(currentBitmap, PixelFormats.Bgr32, null, 0);

            if (srcA.PixelWidth != srcB.PixelWidth || srcA.PixelHeight != srcB.PixelHeight)
            {
                MessageBox.Show("Dimensi gambar tidak sama. Reset zoom terlebih dahulu.");
                return;
            }

            int w = srcA.PixelWidth;
            int h = srcA.PixelHeight;
            int stride = w * 4;

            byte[] a = new byte[h * stride];
            byte[] b = new byte[h * stride];
            byte[] r = new byte[h * stride];

            srcA.CopyPixels(a, stride, 0);
            srcB.CopyPixels(b, stride, 0);

            for (int i = 0; i < a.Length; i += 4)
            {
                int nb = a[i] + b[i];
                int ng = a[i + 1] + b[i + 1];
                int nr = a[i + 2] + b[i + 2];

                r[i] = (byte)(nb > 255 ? 255 : nb);
                r[i + 1] = (byte)(ng > 255 ? 255 : ng);
                r[i + 2] = (byte)(nr > 255 ? 255 : nr);
                r[i + 3] = 255;
            }

            BitmapSource newImg = BitmapSource.Create(
                w, h,
                srcA.DpiX, srcA.DpiY,
                PixelFormats.Bgr32, null,
                r, stride);

            ImageDisplayArea.Source = newImg;
        }



        private void BtnClick_ToggleArithmetic(object sender, RoutedEventArgs e)
        {
            if (ArithmeticOptionsPanel.Visibility == Visibility.Visible)
            {
                ArithmeticOptionsPanel.Visibility = Visibility.Collapsed;
                Btn_ToggleArithmetic.Content = "Operasi Aritmatika";
            }
            else
            {
                ArithmeticOptionsPanel.Visibility = Visibility.Visible;
                Btn_ToggleArithmetic.Content = "Tutup Aritmatika";
            }
        }

        private void BtnClick_ToggleGeometric(object sender, RoutedEventArgs e)
        {
            if (GeometricOptionsPanel.Visibility == Visibility.Visible)
            {
                GeometricOptionsPanel.Visibility = Visibility.Collapsed;
                Btn_ToggleGeometric.Content = "Operasi Geometris";
            }
            else
            {
                GeometricOptionsPanel.Visibility = Visibility.Visible;
                Btn_ToggleGeometric.Content = "Tutup Geometris";
            }
        }

        private void ApplyDistortion()
        {
            if (originalBitmap == null) return;

            // Pakai always Bgr32
            FormatConvertedBitmap srcBmp =
                new FormatConvertedBitmap(originalBitmap, PixelFormats.Bgr32, null, 0);

            int width = srcBmp.PixelWidth;
            int height = srcBmp.PixelHeight;
            int stride = width * 4;

            byte[] src = new byte[height * stride];
            byte[] dst = new byte[height * stride];

            srcBmp.CopyPixels(src, stride, 0);

            // Amplitudo dan panjang gelombang distorsi
            double amplitude = 20.0;   // seberapa kuat geser-x
            double waveLength = 64.0;   // periode gelombang dalam piksel

            for (int y = 0; y < height; y++)
            {
                // offset x bergelombang per baris
                int offsetX = (int)(amplitude * Math.Sin(2.0 * Math.PI * y / waveLength));

                for (int x = 0; x < width; x++)
                {
                    int srcX = x + offsetX;
                    int srcY = y;

                    int dstIndex = (y * stride) + (x * 4);

                    if (srcX >= 0 && srcX < width)
                    {
                        int srcIndex = (srcY * stride) + (srcX * 4);

                        dst[dstIndex] = src[srcIndex];
                        dst[dstIndex + 1] = src[srcIndex + 1];
                        dst[dstIndex + 2] = src[srcIndex + 2];
                        dst[dstIndex + 3] = src[srcIndex + 3];
                    }
                    else
                    {
                        // di luar area, isi hitam transparan
                        dst[dstIndex] = 0;
                        dst[dstIndex + 1] = 0;
                        dst[dstIndex + 2] = 0;
                        dst[dstIndex + 3] = 255;
                    }
                }
            }

            BitmapSource distorted = BitmapSource.Create(
                width, height,
                srcBmp.DpiX, srcBmp.DpiY,
                PixelFormats.Bgr32, null, dst, stride);

            tampil_hasil(distorted);
        }


        private void ApplyTranslation(int dx, int dy)
        {
            if (originalBitmap == null) return;

            FormatConvertedBitmap formattedBitmap =
                new FormatConvertedBitmap(originalBitmap, PixelFormats.Bgr32, null, 0);

            int width = formattedBitmap.PixelWidth;
            int height = formattedBitmap.PixelHeight;
            int stride = width * 4;

            byte[] src = new byte[height * stride];
            byte[] dst = new byte[height * stride];

            formattedBitmap.CopyPixels(src, stride, 0);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int newX = x + dx;
                    int newY = y + dy;

                    int srcIndex = (y * stride) + (x * 4);

                    if (newX >= 0 && newX < width && newY >= 0 && newY < height)
                    {
                        int dstIndex = (newY * stride) + (newX * 4);
                        dst[dstIndex] = src[srcIndex];
                        dst[dstIndex + 1] = src[srcIndex + 1];
                        dst[dstIndex + 2] = src[srcIndex + 2];
                        dst[dstIndex + 3] = src[srcIndex + 3];
                    }
                }
            }

            BitmapSource newBitmap = BitmapSource.Create(
                width, height,
                formattedBitmap.DpiX, formattedBitmap.DpiY,
                PixelFormats.Bgr32, null, dst, stride);

            tampil_hasil(newBitmap);
        }

        private void ApplyZoom(double scale)
        {
            if (originalBitmap == null) return;

            ScaleTransform scaleTransform = new ScaleTransform(scale, scale);
            ImageDisplayArea.RenderTransform = scaleTransform;
        }



        private void SliderZoom_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (originalBitmap == null || sliderZoom == null || !sliderZoom.IsEnabled)
                return;

            double scale = sliderZoom.Value / 100.0; // 100 => 1.0x, 150 => 1.5x, dst.
            ApplyZoom(scale);
        }



        private void ApplyRotation(double angle)
        {
            if (ImageDisplayArea.Source is not BitmapSource currentBitmap) return;

            RotateTransform rotateTransform = new RotateTransform(angle);
            TransformedBitmap transformedBitmap = new TransformedBitmap(currentBitmap, rotateTransform);

            // Update ImageDisplayArea
            tampil_hasil(transformedBitmap);
        }

        private void BtnClick_Histogram(object sender, RoutedEventArgs e)
        {
            BitmapSource? bitmapSource = ImageDisplayArea.Source as BitmapSource;
            if (bitmapSource == null)
            {
                MessageBox.Show("Tidak ada gambar yang dimuat.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                FormatConvertedBitmap formattedBitmap = new FormatConvertedBitmap(bitmapSource, PixelFormats.Bgr32, null, 0);

                // Hitung histogram
                int[] redHistogram = new int[256];
                int[] greenHistogram = new int[256];
                int[] blueHistogram = new int[256];

                int width = formattedBitmap.PixelWidth;
                int height = formattedBitmap.PixelHeight;
                int stride = width * 4; // 4 bytes per pixel (B, G, R, A)
                byte[] pixels = new byte[height * stride];
                formattedBitmap.CopyPixels(pixels, stride, 0);

                for (int i = 0; i < pixels.Length; i += 4)
                {
                    byte blue = pixels[i];
                    byte green = pixels[i + 1];
                    byte red = pixels[i + 2];

                    redHistogram[red]++;
                    greenHistogram[green]++;
                    blueHistogram[blue]++;
                }

                // Buat dan tampilkan window histogram
                ShowHistogramWindow(redHistogram, greenHistogram, blueHistogram);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Gagal membuat histogram: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ShowHistogramWindow(int[] red, int[] green, int[] blue)
        {
            Window histogramWindow = new Window
            {
                Title = "RGB Histogram",
                Width = 850,
                Height = 600,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F5F7FA"))
            };

            Grid mainGrid = new Grid();
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            mainGrid.Margin = new Thickness(20);

            // Red Histogram
            Canvas redCanvas = CreateHistogramCanvas(red, Colors.Red, "Red Channel");
            Grid.SetRow(redCanvas, 0);
            mainGrid.Children.Add(redCanvas);

            // Green Histogram
            Canvas greenCanvas = CreateHistogramCanvas(green, Colors.Green, "Green Channel");
            Grid.SetRow(greenCanvas, 1);
            mainGrid.Children.Add(greenCanvas);

            // Blue Histogram
            Canvas blueCanvas = CreateHistogramCanvas(blue, Colors.Blue, "Blue Channel");
            Grid.SetRow(blueCanvas, 2);
            mainGrid.Children.Add(blueCanvas);

            histogramWindow.Content = mainGrid;
            histogramWindow.ShowDialog();
        }

        private Canvas CreateHistogramCanvas(int[] histogram, Color color, string title)
        {
            Canvas canvas = new Canvas
            {
                Background = Brushes.White,
                Margin = new Thickness(0, 0, 0, 10)
            };

            // Add border effect
            canvas.Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 10,
                ShadowDepth = 0,
                Opacity = 0.1
            };

            // Find max value for scaling
            int maxValue = histogram.Max();

            // Draw title
            TextBlock titleBlock = new TextBlock
            {
                Text = title,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#374151"))
            };
            Canvas.SetLeft(titleBlock, 10);
            Canvas.SetTop(titleBlock, 10);
            canvas.Children.Add(titleBlock);

            // Draw histogram bars
            canvas.SizeChanged += (s, e) =>
            {
                if (e.NewSize.Width > 0 && e.NewSize.Height > 0)
                {
                    // Clear previous bars (kecuali title)
                    var barsToRemove = canvas.Children.OfType<Rectangle>().ToList();
                    foreach (var bar in barsToRemove)
                    {
                        canvas.Children.Remove(bar);
                    }

                    double canvasHeight = e.NewSize.Height - 30; // Ruang untuk bawah
                    double canvasWidth = e.NewSize.Width - 20; // Ruang untuk kiri kanan
                    double barWidth = canvasWidth / 256.0;

                    for (int i = 0; i < histogram.Length; i++)
                    {
                        double barHeight = maxValue > 0 ? (histogram[i] / (double)maxValue) * canvasHeight : 0;

                        Rectangle rect = new Rectangle
                        {
                            Width = Math.Max(1, barWidth),
                            Height = barHeight,
                            Fill = new SolidColorBrush(color),
                            Opacity = 0.7
                        };

                        Canvas.SetLeft(rect, 10 + (i * barWidth));
                        Canvas.SetBottom(rect, 10);
                        canvas.Children.Add(rect);
                    }
                }
            };

            return canvas;
        }

        private void BtnClick_SimpanText(object sender, RoutedEventArgs e)
        {
            BitmapSource? bitmapSource = ImageDisplayArea.Source as BitmapSource;
            if (bitmapSource == null) return;

            SaveFileDialog saveFileDialog = new SaveFileDialog
            {
                Filter = "Text files (*.txt)|*.txt",
                FileName = "nilai_rgb_citra"
            };

            if (saveFileDialog.ShowDialog() == true)
            {
                try
                {
                    FormatConvertedBitmap formattedBitmap = new FormatConvertedBitmap(bitmapSource, PixelFormats.Bgr32, null, 0);
                    int width = formattedBitmap.PixelWidth;
                    int height = formattedBitmap.PixelHeight;
                    int stride = width * 4;
                    byte[] pixels = new byte[height * stride];
                    formattedBitmap.CopyPixels(pixels, stride, 0);

                    System.Text.StringBuilder sb = new System.Text.StringBuilder();
                    sb.AppendLine($"Dimensi: {width} x {height}");

                    for (int y = 0; y < height; y++)
                    {
                        for (int x = 0; x < width; x++)
                        {
                            int index = (y * stride) + (x * 4);
                            byte blue = pixels[index];
                            byte green = pixels[index + 1];
                            byte red = pixels[index + 2];

                            sb.AppendLine($"Piksel ({x},{y}): R={red}, G={green}, B={blue}");
                        }
                    }
                    File.WriteAllText(saveFileDialog.FileName, sb.ToString());
                    MessageBox.Show($"Data RGB berhasil disimpan.", "Sukses", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Gagal menyimpan data RGB: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnClick_SimpanGambar(object sender, RoutedEventArgs e)
        {
            if (ImageDisplayArea.Source == null) return;

            SaveFileDialog saveFileDialog = new SaveFileDialog
            {
                Filter = "PNG Image (*.png)|*.png|JPEG Image (*.jpg)|*.jpg",
                FileName = "hasil_proses"
            };

            if (saveFileDialog.ShowDialog() == true)
            {
                BitmapEncoder? encoder = saveFileDialog.FilterIndex switch
                {
                    1 => new PngBitmapEncoder(), // Pilihan 1: PNG
                    2 => new JpegBitmapEncoder(), // Pilihan 2: JPEG
                    _ => null
                };

                BitmapSource? bitmapSource = ImageDisplayArea.Source as BitmapSource;
                if (bitmapSource != null && encoder != null)
                {
                    encoder.Frames.Add(BitmapFrame.Create(bitmapSource));
                    try
                    {
                        using (var fileStream = new FileStream(saveFileDialog.FileName, FileMode.Create))
                        {
                            encoder.Save(fileStream);
                        }
                        MessageBox.Show("File gambar berhasil disimpan.", "Sukses", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Gagal menyimpan file: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }
    }
}