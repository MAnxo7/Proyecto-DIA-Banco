using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Logica;

namespace PROYECTO;

/// <summary>
/// Ventana principal: clientes a la izquierda, cuentas del cliente a la derecha
/// y, con una cuenta elegida, acceso a sus transferencias y préstamos.
/// Los datos se cargan al arrancar y se guardan solos (banco.xml).
/// </summary>
public partial class PrincipalWindow : Window
{
    private readonly Banco banco = Banco.getInstancia();

    private Cliente? ClienteSeleccionado => ListaClientes.SelectedItem as Cliente;
    private Cuenta? CuentaSeleccionada => ListaCuentas.SelectedItem as Cuenta;

    public PrincipalWindow()
    {
        InitializeComponent();

        BuscarClienteTxt.TextChanged += (_, _) => RefrescarClientes();
        ListaClientes.SelectionChanged += (_, _) => RefrescarCuentas();
        ListaCuentas.SelectionChanged += (_, _) => AlCambiarCuenta();

        // Todo se abre dentro de esta misma ventana
        TransferenciasBtn.Click += (_, _) =>
        {
            if (CuentaSeleccionada is Cuenta c)
                Navegar("Transferencias", $"Cuenta {c.CCC}", new TransferenciasCuentaWindow(c.CCC));
        };
        PrestamosBtn.Click += (_, _) =>
        {
            if (CuentaSeleccionada is Cuenta c)
                Navegar("Préstamos", $"Cuenta {c.CCC}", new PrestamosCuentaWindow(c.CCC));
        };
        GestionarClientesBtn.Click += (_, _) =>
            Navegar("Gestión de clientes", "Altas, bajas y modificaciones", new ClientesWindow(banco.gestionBancaria));
        GestionarCuentasBtn.Click += (_, _) =>
        {
            if (ClienteSeleccionado is Cliente c)
                Navegar("Cuentas", $"{c.Nombre} ({c.Dni})", new GCuentasWindow(c.Dni, CuentaSeleccionada?.CCC));
            else
                Navegar("Cuentas", "Todas las cuentas del banco", new GCuentasWindow());
        };

        // Volver al inicio en cualquier momento: botón o tecla Esc
        InicioBtn.Click += (_, _) => VolverAInicio();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && Contenido.IsVisible)
            {
                VolverAInicio();
                e.Handled = true;
            }
        };

        // Los datos ya se cargaron al arrancar la aplicación
        RefrescarClientes();
        Estado(banco.Estado, error: banco.Estado.StartsWith("Error"));
    }

    // ---------------------------- Navegación ----------------------------

    private void Navegar(string titulo, string subtitulo, Control pantalla)
    {
        TituloTxt.Text = titulo;
        SubtituloTxt.Text = subtitulo;
        Contenido.Content = pantalla;
        Contenido.IsVisible = true;
        InicioPanel.IsVisible = false;
        InicioBtn.IsVisible = true;
    }

    private void VolverAInicio()
    {
        Contenido.Content = null;
        Contenido.IsVisible = false;
        InicioPanel.IsVisible = true;
        InicioBtn.IsVisible = false;
        TituloTxt.Text = "Banco";
        SubtituloTxt.Text = "Clientes, cuentas, transferencias y préstamos";
        RefrescarClientes();   // por si han cambiado saldos, clientes o cuentas
    }

    // ---------------------------- Listas ----------------------------

    private void RefrescarClientes()
    {
        var actual = ClienteSeleccionado;
        ListaClientes.ItemsSource = banco.gestionBancaria.Filtrar(BuscarClienteTxt.Text ?? "").ToList();
        if (actual != null && banco.gestionBancaria.Existe(actual.Dni))
            ListaClientes.SelectedItem = banco.gestionBancaria.Buscar(actual.Dni);
        RefrescarCuentas();
    }

    private void RefrescarCuentas()
    {
        string? cccActual = CuentaSeleccionada?.CCC;
        var cliente = ClienteSeleccionado;

        if (cliente is null)
        {
            ClienteSeleccionadoTxt.Text = "Selecciona un cliente para ver sus cuentas";
            ListaCuentas.ItemsSource = null;
        }
        else
        {
            var cuentas = banco.gestionCuentas.BuscarPorTitular(cliente.Dni);
            ClienteSeleccionadoTxt.Text = cuentas.Count == 0
                ? $"{cliente.Nombre} no tiene cuentas todavía"
                : $"{cliente.Nombre} · {cuentas.Count} cuenta(s) · Total: {cuentas.Sum(c => c.Saldo):N2} €";
            ListaCuentas.ItemsSource = cuentas;
            if (cccActual != null)
                ListaCuentas.SelectedItem = cuentas.FirstOrDefault(c => c.CCC == cccActual);
        }

        AlCambiarCuenta();
    }

    private void AlCambiarCuenta()
    {
        var cuenta = CuentaSeleccionada;

        TransferenciasBtn.IsEnabled = cuenta is not null;
        PrestamosBtn.IsEnabled = cuenta is not null;
        DetalleCuentaPanel.IsVisible = cuenta is not null;

        if (cuenta is null) return;

        int nTransf = banco.gestionTransferencias.GetAllTransferencias()
            .Count(t => t.CCC_Origen == cuenta.CCC || t.CCC_Destino == cuenta.CCC);
        int nPrest = banco.gestionPrestamos.BuscaPorCuenta(cuenta.CCC).Count;

        var titulares = cuenta.Titulares
            .Select(dni => banco.gestionBancaria.Buscar(dni)?.Nombre ?? dni);

        DetalleCuentaTxt.Text =
            $"Titulares: {string.Join(", ", titulares)}\n" +
            $"Apertura: {cuenta.FechaApertura:dd/MM/yyyy}   ·   Interés: {cuenta.InteresMensual} %\n" +
            $"{nTransf} transferencia(s)   ·   {nPrest} préstamo(s)";
    }

    private void Estado(string msg, bool error = false)
    {
        EstadoTxt.Text = msg;
        EstadoTxt.Foreground = error ? Brushes.IndianRed : Brushes.Gray;
    }
}
