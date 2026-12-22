using System;
using System.Threading.Tasks;
using System.Windows;
using klick.Services;

namespace klick
{
    public partial class SplashWindow : Window
    {
        public SplashWindow()
        {
            InitializeComponent();
            Loaded += SplashWindow_Loaded;
        }

        private async void SplashWindow_Loaded(object sender, RoutedEventArgs e)
        {
            BackgroundRemovalService? bgService = null;
            string? initError = null;

            TxtSplashStatus.Text = "Cargando motor IA local (RMBG-1.4)...";
            SplashProgress.Value = 30;

            // Cargar el modelo ONNX en segundo plano sin congelar la interfaz
            await Task.Run(() =>
            {
                try
                {
                    bgService = new BackgroundRemovalService();
                }
                catch (Exception ex)
                {
                    initError = ex.Message;
                }
            });

            SplashProgress.Value = 75;
            TxtSplashStatus.Text = "Preparando espacio de trabajo...";
            await Task.Delay(450);

            SplashProgress.Value = 100;
            TxtSplashStatus.Text = "¡Listo!";
            await Task.Delay(250);

            var mainWindow = new MainWindow(bgService, initError);
            Application.Current.MainWindow = mainWindow;
            mainWindow.Show();
            this.Close();
        }
    }
}