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
        // Al arrancar se carga banco.xml
        Logica.Banco.getInstancia().Iniciar();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new PrincipalWindow();

            // y al cerrar se guarda
            desktop.Exit += (_, _) => Logica.Banco.getInstancia().Autoguardar();
        }

        base.OnFrameworkInitializationCompleted();
    }
}