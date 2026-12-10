using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace PROYECTO;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        // Carga automática al arrancar (banco.xml)
        Logica.Banco.getInstancia().Iniciar();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new PrincipalWindow();

            // Guardado automático al cerrar la aplicación
            desktop.Exit += (_, _) => Logica.Banco.getInstancia().Autoguardar();
        }

        base.OnFrameworkInitializationCompleted();
    }
}