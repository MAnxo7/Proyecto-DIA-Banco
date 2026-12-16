using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Media;
using Logica;

namespace PROYECTO;

public partial class ClientesWindow : UserControl
{

    private readonly GestionClientes gestor;

    // Cliente que se está editando, o null si es un alta
    private Cliente? editando;

    public ClientesWindow() : this(Banco.getInstancia().gestionBancaria) { }

    // Para usar el gestor compartido de Banco
    public ClientesWindow(GestionClientes gestor)
    {
        this.gestor = gestor;
        InitializeComponent();

        NuevoClienteBtn.Click += (_, _) => QuitarSeleccion();
        CancelarBtn.Click += (_, _) => QuitarSeleccion();
        GuardarBtn.Click += (_, _) => Guardar();
        EliminarBtn.Click += (_, _) => DarDeBaja();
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

            Banco.getInstancia().Autoguardar();
            RefrescarLista();
        }
        catch (Exception ex)
        {
            Estado(ex.Message, error: true);
        }
    }

    // Baja. Si el cliente es titular de alguna cuenta, GestionClientes lanza
    // una excepción y se muestra el error en la barra de estado.
    private void DarDeBaja()
    {
        if (editando == null) return;

        string dni = editando.Dni;
        try
        {
            gestor.Baja(dni);
            Banco.getInstancia().Autoguardar();
            QuitarSeleccion();
            RefrescarLista();
            Estado($"Cliente {dni} dado de baja.");
        }
        catch (Exception ex)
        {
            Estado(ex.Message, error: true);
        }
    }

    private void Estado(string msg, bool error = false)
    {
        EstadoTxt.Text = msg;
        EstadoTxt.Foreground = error ? Brushes.IndianRed : Brushes.Gray;
    }
}