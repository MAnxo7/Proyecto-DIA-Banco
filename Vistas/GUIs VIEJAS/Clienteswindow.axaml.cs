using Avalonia.Controls;
using Avalonia.Media;
using Logica;

namespace PROYECTO;

public partial class ClientesWindow : Window
{
    private const string RutaXml = "clientes.xml";

    private readonly GestionClientes gestor;

    // Cliente que se está editando, o null si es un alta
    private Cliente? editando;
    private bool confirmarBorrado;

    public ClientesWindow() : this(new GestionClientes()) { }

    // Para usar el gestor compartido de Banco
    public ClientesWindow(GestionClientes gestor)
    {
        this.gestor = gestor;
        InitializeComponent();

        NuevoClienteBtn.Click += (_, _) => QuitarSeleccion();
        CancelarBtn.Click += (_, _) => QuitarSeleccion();
        GuardarBtn.Click += (_, _) => Guardar();
        EliminarBtn.Click += (_, _) => Eliminar();
        CargarXMLBtn.Click += (_, _) => CargarXml();
        GuardarXMLBtn.Click += (_, _) => GuardarXml();
        ListaClientes.SelectionChanged += (_, _) => AlCambiarSeleccion();
        BuscarTxt.TextChanged += (_, _) => RefrescarLista();

        RefrescarLista();
        QuitarSeleccion();
    }

    // Recarga la lista aplicando el filtro de búsqueda
    private void RefrescarLista()
    {
        var actual = editando;
        ListaClientes.ItemsSource = gestor.Filtrar(BuscarTxt.Text ?? "").ToList();
        if (actual != null) ListaClientes.SelectedItem = actual;
    }

    // Quita la selección y vacía el formulario (modo alta)
    private void QuitarSeleccion()
    {
        editando = null;
        ListaClientes.SelectedItem = null;
        ModoTxt.Text = "Nuevo cliente";
        DniTxt.IsReadOnly = false;
        DniTxt.Text = NombreTxt.Text = TelefonoTxt.Text = EmailTxt.Text = DireccionTxt.Text = "";
        EliminarBtn.IsEnabled = false;
        ResetBorrado();
    }

    // Rellena el formulario con el cliente seleccionado (modo modificación)
    private void AlCambiarSeleccion()
    {
        if (ListaClientes.SelectedItem is not Cliente c) return;

        editando = c;
        ModoTxt.Text = "Modificar cliente";
        DniTxt.Text = c.Dni;
        DniTxt.IsReadOnly = true; // el DNI es la clave, no se modifica
        NombreTxt.Text = c.Nombre;
        TelefonoTxt.Text = c.Telefono;
        EmailTxt.Text = c.Email;
        DireccionTxt.Text = c.Direccion;
        EliminarBtn.IsEnabled = true;
        ResetBorrado();
    }

    // Alta o modificación
    private void Guardar()
    {
        try
        {
            if (editando == null)
            {
                var nuevo = new Cliente(DniTxt.Text ?? "", NombreTxt.Text ?? "", TelefonoTxt.Text ?? "",
                                        EmailTxt.Text ?? "", DireccionTxt.Text ?? "");
                gestor.Alta(nuevo);
                editando = nuevo;
                Estado($"Cliente {nuevo.Dni} dado de alta.");
            }
            else
            {
                gestor.Modificar(editando.Dni, NombreTxt.Text ?? "", TelefonoTxt.Text ?? "",
                                 EmailTxt.Text ?? "", DireccionTxt.Text ?? "");
                Estado($"Cliente {editando.Dni} modificado.");
            }

            RefrescarLista();
        }
        catch (Exception ex)
        {
            Estado(ex.Message, error: true);
        }
    }

    // Baja (pide confirmación con un segundo clic)
    private void Eliminar()
    {
        if (editando == null) return;

        if (!confirmarBorrado)
        {
            confirmarBorrado = true;
            EliminarBtn.Content = "¿Seguro? Pulsa otra vez";
            return;
        }

        string dni = editando.Dni;
        try
        {
            gestor.Baja(dni);
        }
        catch (InvalidOperationException ex)
        {
            ResetBorrado();
            Estado(ex.Message, error: true);
            return;
        }

        QuitarSeleccion();
        RefrescarLista();
        Estado($"Cliente {dni} eliminado.");
    }

    private void ResetBorrado()
    {
        confirmarBorrado = false;
        EliminarBtn.Content = "Eliminar";
    }

    private void CargarXml()
    {
        try
        {
            if (!File.Exists(RutaXml))
            {
                Estado($"No existe {RutaXml}.", error: true);
                return;
            }
            gestor.Cargar(RutaXml);
            QuitarSeleccion();
            RefrescarLista();
            Estado($"{gestor.Count} cliente(s) cargados de {RutaXml}.");
        }
        catch (Exception ex)
        {
            Estado("Error al cargar: " + ex.Message, error: true);
        }
    }

    private void GuardarXml()
    {
        try
        {
            gestor.Guardar(RutaXml);
            Estado($"{gestor.Count} cliente(s) guardados en {RutaXml}.");
        }
        catch (Exception ex)
        {
            Estado("Error al guardar: " + ex.Message, error: true);
        }
    }

    private void Estado(string msg, bool error = false)
    {
        EstadoTxt.Text = msg;
        EstadoTxt.Foreground = error ? Brushes.IndianRed : Brushes.Gray;
    }
}