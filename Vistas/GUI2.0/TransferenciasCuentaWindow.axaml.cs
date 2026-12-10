using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Media;
using Logica;

namespace PROYECTO;

/// <summary>Transferencias de una cuenta (como origen o como destino).</summary>
public partial class TransferenciasCuentaWindow : UserControl
{
    // Elemento del desplegable de destino: "CCC — Nombre del titular"
    private sealed record OpcionDestino(string Ccc, string Texto)
    {
        public override string ToString() => Texto;
    }

    private readonly Banco banco = Banco.getInstancia();
    private readonly string ccc;
    private List<OpcionDestino> destinos = new();

    private Transferencia? Seleccionada => ListaTransferencias.SelectedItem as Transferencia;
    private bool EsExterna => ExternaChk.IsChecked == true;

    // Constructor vacío solo para el diseñador de Avalonia
    public TransferenciasCuentaWindow() : this("") { }

    public TransferenciasCuentaWindow(string ccc)
    {
        this.ccc = ccc;
        InitializeComponent();
        CuentaTxt.Text = ccc;

        CargarDestinos();

        ExternaChk.IsCheckedChanged += (_, _) => ActualizarTipoDestino();
        ListaTransferencias.SelectionChanged += (_, _) => AlCambiarSeleccion();
        NuevaBtn.Click += (_, _) => QuitarSeleccion();
        GuardarBtn.Click += (_, _) => Guardar();
        EliminarBtn.Click += (_, _) => Eliminar();

        RefrescarLista();
        QuitarSeleccion();
    }

    // Todas las cuentas del banco menos la propia, con el nombre de sus titulares
    private void CargarDestinos()
    {
        destinos = banco.gestionCuentas.ObtenerTodas()
            .Where(c => c.CCC != ccc)
            .OrderBy(c => c.CCC)
            .Select(c => new OpcionDestino(c.CCC, $"{c.CCC}  —  {NombresTitulares(c)}"))
            .ToList();
        DestinoCombo.ItemsSource = destinos;
    }

    private string NombresTitulares(Cuenta c) =>
        string.Join(", ", c.Titulares.Select(dni => banco.gestionBancaria.Buscar(dni)?.Nombre ?? dni));

    // Con "otro banco" se escribe el CCC a mano; si no, se elige de la lista
    private void ActualizarTipoDestino()
    {
        DestinoCombo.IsVisible = !EsExterna;
        CccExternoTxt.IsVisible = EsExterna;
    }

    private void RefrescarLista()
    {
        var lista = banco.gestionTransferencias.GetAllTransferencias()
            .Where(t => t.CCC_Origen == ccc || t.CCC_Destino == ccc)
            .OrderByDescending(t => t.Fecha)
            .ToList();

        ListaTransferencias.ItemsSource = lista;
        SaldoTxt.Text = banco.gestionCuentas.ExisteCuenta(ccc)
            ? $"{banco.gestionCuentas.ConsultarSaldo(ccc):N2} €"
            : "-";
        Estado($"{lista.Count} transferencia(s) en esta cuenta.");
    }

    private void QuitarSeleccion()
    {
        ListaTransferencias.SelectedItem = null;
        ModoTxt.Text = "Nueva transferencia";
        GuardarBtn.Content = "Realizar transferencia";
        CccOrigenTxt.Text = ccc;
        ExternaChk.IsChecked = false;
        DestinoCombo.SelectedItem = null;
        CccExternoTxt.Text = "";
        ImporteNum.Value = null;
        FechaPicker.SelectedDate = DateTime.Today;
        PeriodicaChk.IsChecked = false;
        EliminarBtn.IsEnabled = false;
        GuardarBtn.IsEnabled = true;
        ActualizarTipoDestino();
    }

    private void AlCambiarSeleccion()
    {
        if (Seleccionada is not Transferencia t) return;

        ModoTxt.Text = $"Transferencia nº {t.Id_transferencia}";
        GuardarBtn.Content = "Guardar cambios";
        CccOrigenTxt.Text = t.CCC_Origen;

        var opcion = destinos.FirstOrDefault(d => d.Ccc == t.CCC_Destino);
        bool externa = opcion is null && t.CCC_Destino != ccc;
        ExternaChk.IsChecked = externa;
        DestinoCombo.SelectedItem = opcion;
        CccExternoTxt.Text = externa ? t.CCC_Destino : "";

        ImporteNum.Value = t.Importe;
        FechaPicker.SelectedDate = t.Fecha;
        PeriodicaChk.IsChecked = t.EsPeriodica;
        EliminarBtn.IsEnabled = true;
        ActualizarTipoDestino();

        // Solo se pueden modificar las que salen de esta cuenta
        GuardarBtn.IsEnabled = t.CCC_Origen == ccc;
        if (t.CCC_Origen != ccc)
            Estado("Esta transferencia la recibió esta cuenta: solo se puede anular desde aquí.");
    }

    private void Guardar()
    {
        string destino = EsExterna
            ? (CccExternoTxt.Text ?? "").Trim()
            : (DestinoCombo.SelectedItem as OpcionDestino)?.Ccc ?? "";
        decimal? importe = ImporteNum.Value;
        DateTime? fecha = FechaPicker.SelectedDate;
        bool periodica = PeriodicaChk.IsChecked == true;

        if (destino == "") { Estado(EsExterna ? "Escribe el CCC de destino." : "Elige la cuenta de destino.", true); return; }
        if (importe is null || importe <= 0) { Estado("El importe tiene que ser mayor que 0.", true); return; }
        if (fecha is null) { Estado("Falta la fecha.", true); return; }

        try
        {
            string msg;
            if (Seleccionada is Transferencia t)
            {
                banco.ModificarTransferencia(t.Id_transferencia, destino, importe.Value, fecha.Value, periodica, EsExterna);
                msg = $"Transferencia nº {t.Id_transferencia} modificada.";
            }
            else
            {
                banco.RealizarTransferencia(ccc, destino, importe.Value, fecha.Value, periodica, EsExterna);
                msg = $"Transferencia de {importe:N2} € realizada.";
            }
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
        if (Seleccionada is not Transferencia t) return;

        try
        {
            banco.AnularTransferencia(t.Id_transferencia);
            RefrescarLista();
            QuitarSeleccion();
            Estado($"Transferencia nº {t.Id_transferencia} anulada: el dinero ha vuelto al origen.");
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
