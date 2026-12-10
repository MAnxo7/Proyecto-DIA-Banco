using System;
using System.Collections.Generic;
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

    // Opción del desplegable de destino del saldo: "CCC — Titulares"
    private sealed record OpcionDestino(string Ccc, string Texto)
    {
        public override string ToString() => Texto;
    }

    public ClientesWindow() : this(Banco.getInstancia().gestionBancaria) { }

    // Para usar el gestor compartido de Banco
    public ClientesWindow(GestionClientes gestor)
    {
        this.gestor = gestor;
        InitializeComponent();

        NuevoClienteBtn.Click += (_, _) => QuitarSeleccion();
        CancelarBtn.Click += (_, _) => QuitarSeleccion();
        GuardarBtn.Click += (_, _) => Guardar();
        EliminarBtn.Click += (_, _) => MostrarBaja();
        CancelarBajaBtn.Click += (_, _) => ResetBorrado();
        ConfirmarBajaBtn.Click += (_, _) => ConfirmarBaja();
        ExternaBajaChk.IsCheckedChanged += (_, _) => ActualizarDestinoBaja();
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

            Banco.getInstancia().Autoguardar();
            RefrescarLista();
        }
        catch (Exception ex)
        {
            Estado(ex.Message, error: true);
        }
    }

    // ------------------------------ Baja ------------------------------

    private Banco banco => Banco.getInstancia();

    // Paso 1: enseñar qué va a pasar con sus cuentas antes de confirmar
    private void MostrarBaja()
    {
        if (editando == null) return;

        ResumenBaja r;
        try { r = banco.PrepararBaja(editando.Dni); }
        catch (Exception ex) { Estado(ex.Message, error: true); return; }

        var lineas = new List<string>();
        if (r.Propias.Count == 0 && r.Compartidas.Count == 0)
            lineas.Add("No tiene cuentas: solo se eliminará el cliente.");
        if (r.Propias.Count > 0)
            lineas.Add($"• Se cerrarán {r.Propias.Count} cuenta(s) donde es el único titular: " +
                       string.Join(", ", r.Propias.Select(c => $"{c.CCC} ({c.Saldo:N2} €)")));
        if (r.Compartidas.Count > 0)
            lineas.Add($"• Dejará de ser titular de {r.Compartidas.Count} cuenta(s) compartida(s), que seguirán abiertas.");
        if (r.NecesitaDestino)
            lineas.Add($"• Se transferirá el saldo restante: {r.SaldoACerrar:N2} €.");
        lineas.Add("• Las transferencias hechas se conservan como historial.");
        if (!r.SePuede)
            lineas.Add("✖ No se puede dar de baja: tiene préstamos pendientes en " +
                       string.Join(", ", r.ConPrestamos.Select(c => c.CCC)) + ". Cancélalos primero.");

        ResumenBajaTxt.Text = string.Join("\n", lineas);
        ConfirmarBajaBtn.IsEnabled = r.SePuede;

        // Destino del saldo: cualquier cuenta del banco que no se vaya a cerrar
        DestinoBajaPanel.IsVisible = r.SePuede && r.NecesitaDestino;
        var cerradas = r.Propias.Select(c => c.CCC).ToHashSet();
        DestinoBajaCombo.ItemsSource = banco.gestionCuentas.ObtenerTodas()
            .Where(c => !cerradas.Contains(c.CCC))
            .OrderBy(c => c.CCC)
            .Select(c => new OpcionDestino(c.CCC, $"{c.CCC}  —  {Titulares(c)}"))
            .ToList();
        DestinoBajaCombo.SelectedItem = null;
        ExternaBajaChk.IsChecked = false;
        CccExternoBajaTxt.Text = "";
        ActualizarDestinoBaja();

        BajaPanel.IsVisible = true;
        EliminarBtn.IsEnabled = false;
    }

    private string Titulares(Cuenta c) =>
        string.Join(", ", c.Titulares.Select(dni => gestor.Buscar(dni)?.Nombre ?? dni));

    private void ActualizarDestinoBaja()
    {
        bool externa = ExternaBajaChk.IsChecked == true;
        DestinoBajaCombo.IsVisible = !externa;
        CccExternoBajaTxt.IsVisible = externa;
    }

    // Paso 2: ejecutar la baja
    private void ConfirmarBaja()
    {
        if (editando == null) return;

        string dni = editando.Dni;
        bool externa = ExternaBajaChk.IsChecked == true;
        string? destino = null;
        if (DestinoBajaPanel.IsVisible)
        {
            destino = externa
                ? (CccExternoBajaTxt.Text ?? "").Trim()
                : (DestinoBajaCombo.SelectedItem as OpcionDestino)?.Ccc;
        }

        try
        {
            banco.DarDeBajaCliente(dni, destino, externa);
        }
        catch (Exception ex)
        {
            Estado(ex.Message, error: true);
            return;
        }

        QuitarSeleccion();
        RefrescarLista();
        Estado($"Cliente {dni} dado de baja.");
    }

    // Oculta el panel de baja
    private void ResetBorrado()
    {
        BajaPanel.IsVisible = false;
        EliminarBtn.IsEnabled = editando != null;
    }

    private void Estado(string msg, bool error = false)
    {
        EstadoTxt.Text = msg;
        EstadoTxt.Foreground = error ? Brushes.IndianRed : Brushes.Gray;
    }
}