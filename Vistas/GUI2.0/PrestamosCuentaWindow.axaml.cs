using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Media;
using GestionBancaria;
using Logica;

namespace PROYECTO;

/// <summary>Préstamos asociados a una cuenta.</summary>
public partial class PrestamosCuentaWindow : UserControl
{
    private readonly Banco banco = Banco.getInstancia();
    private GestionPrestamos gestor => banco.gestionPrestamos;
    private readonly string ccc;

    private Prestamo? Seleccionado => ListaPrestamos.SelectedItem as Prestamo;
    private TipoPrestamo TipoElegido =>
        TipoCombo.SelectedItem is TipoPrestamo t ? t : TipoPrestamo.Consumo;

    // Constructor vacío solo para el diseñador de Avalonia
    public PrestamosCuentaWindow() : this("") { }

    public PrestamosCuentaWindow(string ccc)
    {
        this.ccc = ccc;
        InitializeComponent();
        CuentaTxt.Text = ccc;

        TipoCombo.ItemsSource = Enum.GetValues<TipoPrestamo>();
        TipoCombo.SelectedIndex = 0;

        TipoCombo.SelectionChanged += (_, _) => AlCambiarTipo();
        ImporteNum.ValueChanged += (_, _) => ActualizarResumen();
        CuotasNum.ValueChanged += (_, _) => ActualizarResumen();
        ListaPrestamos.SelectionChanged += (_, _) => AlCambiarSeleccion();
        NuevoBtn.Click += (_, _) => QuitarSeleccion();
        GuardarBtn.Click += (_, _) => Guardar();
        EliminarBtn.Click += (_, _) => Eliminar();

        RefrescarLista();
        QuitarSeleccion();
    }

    private void RefrescarLista()
    {
        var lista = gestor.BuscaPorCuenta(ccc);
        ListaPrestamos.ItemsSource = lista;
        ActualizarTitulo();
        Estado($"{lista.Count} préstamo(s) en esta cuenta.");
    }

    // Título con el saldo actual de la cuenta
    private void ActualizarTitulo()
    {
        string saldo = banco.gestionCuentas.ExisteCuenta(ccc)
            ? $"{banco.gestionCuentas.ConsultarSaldo(ccc):N2} €"
            : "-";
        SaldoTxt.Text = saldo;
    }

    private void QuitarSeleccion()
    {
        ListaPrestamos.SelectedItem = null;
        ModoTxt.Text = "Nuevo préstamo";
        GuardarBtn.Content = "Conceder préstamo";
        TipoCombo.IsEnabled = true;          // el tipo solo se elige al crear
        TipoCombo.SelectedItem = TipoPrestamo.Consumo;
        ImporteNum.Value = null;
        CuotasNum.Value = Prestamo.MinCuotas;
        FechaPicker.SelectedDate = DateTime.Today;
        EliminarBtn.IsEnabled = false;
        AlCambiarTipo();
    }

    private void AlCambiarSeleccion()
    {
        if (Seleccionado is not Prestamo p) return;

        ModoTxt.Text = $"Préstamo nº {p.Id}";
        GuardarBtn.Content = "Guardar cambios";
        TipoCombo.SelectedItem = p.Tipo;
        TipoCombo.IsEnabled = false;         // el tipo no se puede cambiar
        ImporteNum.Value = p.ImportePedido;
        CuotasNum.Value = p.NumCuotas;
        FechaPicker.SelectedDate = p.Fecha;
        EliminarBtn.IsEnabled = true;
        AlCambiarTipo();
    }

    // Ajusta el máximo de cuotas al tipo (consumo 120, vivienda 360)
    private void AlCambiarTipo()
    {
        int max = Prestamo.MaxCuotasDe(TipoElegido);
        CuotasNum.Maximum = max;
        CuotasLbl.Text = $"Nº de cuotas ({Prestamo.MinCuotas} - {max})";
        ActualizarResumen();
    }

    // Muestra el total con costes y la cuota estimada
    private void ActualizarResumen()
    {
        decimal? importe = ImporteNum.Value;
        decimal? cuotas = CuotasNum.Value;
        if (importe is null || importe <= 0 || cuotas is null || cuotas <= 0)
        {
            ResumenTxt.Text = "Introduce importe y cuotas para ver la cuota.";
            return;
        }

        decimal costes = TipoElegido == TipoPrestamo.Vivienda ? 0.05m : 0.08m;
        decimal total = Math.Round(importe.Value * (1 + costes), 2);
        decimal cuota = Math.Round(total / cuotas.Value, 2);
        ResumenTxt.Text = $"Total a devolver: {total:N2} € ({costes:P0} de costes)\nCuota: {cuota:N2} €";
    }

    private void Guardar()
    {
        decimal? importe = ImporteNum.Value;
        decimal? cuotas = CuotasNum.Value;
        DateTime? fecha = FechaPicker.SelectedDate;

        if (importe is null || importe <= 0) { Estado("El importe tiene que ser mayor que 0.", true); return; }
        if (cuotas is null) { Estado("Falta el número de cuotas.", true); return; }
        if (fecha is null) { Estado("Falta la fecha.", true); return; }

        try
        {
            if (Seleccionado is Prestamo p)
            {
                banco.ModificarPrestamo(p.Id, importe.Value, (int)cuotas.Value, fecha.Value);
                Estado($"Préstamo {p.Id} modificado.");
            }
            else
            {
                var nuevo = banco.ConcederPrestamo(TipoElegido, ccc, importe.Value, (int)cuotas.Value, fecha.Value);
                Estado($"Préstamo {nuevo.Id} concedido: {nuevo.ImportePedido:N2} € ingresados en la cuenta.");
            }
            string msg = EstadoTxt.Text ?? "";
            RefrescarLista();
            QuitarSeleccion();
            Estado(msg);
        }
        catch (Exception ex)
        {
            Estado(ex.Message, true);
        }
    }

    private void Eliminar()
    {
        if (Seleccionado is not Prestamo p) return;

        try
        {
            banco.CancelarPrestamo(p.Id);
            RefrescarLista();
            QuitarSeleccion();
            Estado($"Préstamo {p.Id} cancelado ({p.ImportePedido:N2} € retirados de la cuenta).");
        }
        catch (Exception ex)
        {
            Estado(ex.Message, true);
        }
    }

    private void Estado(string msg, bool error = false)
    {
        EstadoTxt.Text = msg;
        EstadoTxt.Foreground = error ? Brushes.IndianRed : Brushes.Gray;
    }
}
