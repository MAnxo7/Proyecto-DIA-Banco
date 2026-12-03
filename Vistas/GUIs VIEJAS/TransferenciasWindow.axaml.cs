using Avalonia.Controls;
using Avalonia.Markup.Xaml.Converters;
using Avalonia.Media;
using Logica;

namespace PROYECTO;

public partial class TransferenciasWindow : Window
{
    private const string RutaXml = "transferencias.xml";

    private GestionTransferencias gestor = new((ccc) => true);

    // Fila elegida en la lista, o null si no hay ninguna
    private Transferencia? SeleccionadaEnLista => ListaTransferencias.SelectedItem as Transferencia;

    public TransferenciasWindow()
    {
        InitializeComponent();

        NuevaTransferenciaBtn.Click += (_, _) => QuitarSeleccion();
        CancelarBtn.Click += (_, _) => QuitarSeleccion();
        GuardarBtn.Click += (_, _) => Guardar();
        EliminarBtn.Click += (_, _) => Eliminar();
        CargarXMLBtn.Click += (_, _) => CargarXml();
        GuardarXMLBtn.Click += (_, _) => GuardarXml();
        ListaTransferencias.SelectionChanged += (_, _) => AlCambiarSeleccion();

        RefrescarLista();
    }

    // Quita la selección y vacía el formulario
    private void QuitarSeleccion()
    {
        ListaTransferencias.SelectedItem = null;
        LimpiarFormulario();
    }

    // Deja el formulario en blanco
    private void LimpiarFormulario()
    {
        PuntualRadio.IsChecked = true;
        CccOrigenTxt.Text = "";
        CccDestinoTxt.Text = "";
        ImporteNum.Value = null;
        FechaPicker.SelectedDate = null;
    }

    // Actualiza el formulario según la fila elegida
    private void AlCambiarSeleccion()
    {
        if (SeleccionadaEnLista is null)
        {
            LimpiarFormulario();
        }
        else
        {
            RellenarFormulario(SeleccionadaEnLista);
        }
    }

    // Muestra la lista de transferencias del gestor y actualiza el estado
    private void RefrescarLista()
    {
        ListaTransferencias.ItemsSource = gestor.GetAllTransferencias();
        string estado = "Sin transferencias";
        if (gestor.CountTransferencias > 0)
        {
            estado = $"Hay {gestor.CountTransferencias} transferencias registradas.";
        }
        EstadoTxt.Text = estado;
        EstadoTxt.Background = Brushes.Transparent;
    }

    // Rellena el formulario con una transferencia dada
    private void RellenarFormulario(Transferencia transferencia)
    {
        PuntualRadio.IsChecked = !transferencia.EsPeriodica;
        PeriodicaRadio.IsChecked = transferencia.EsPeriodica;
        CccOrigenTxt.Text = transferencia.CCC_Origen;
        CccDestinoTxt.Text = transferencia.CCC_Destino;
        ImporteNum.Value = transferencia.Importe;
        FechaPicker.SelectedDate = transferencia.Fecha;
    }

    // Devuelve el error del formulario, o null si está bien
    private string? ValidarFormulario()
    {
        string origen = (CccOrigenTxt.Text ?? "").Trim();
        string destino = (CccDestinoTxt.Text ?? "").Trim();
        decimal? importe = ImporteNum.Value;

        if (origen == "")
        {
            return "Falta la cuenta de origen";
        }
        if (destino == "")
        {
            return "Falta la cuenta de destino";
        }
        if (string.Equals(origen, destino, StringComparison.OrdinalIgnoreCase))
        {
            return "Las dos cuentas son la misma";
        }
        if (importe == null)
        {
            return "Falta el importe";
        }
        if (importe <= 0)
        {
            return "El importe tiene que ser mayor que 0";
        }
        if (importe != Math.Round(importe.Value, 2))
        {
            return "El importe solo admite dos decimales";
        }
        if (FechaPicker.SelectedDate == null)
        {
            return "Falta la fecha";
        }

        return null;
    }

    // Crea la transferencia si no hay selección, o modifica la seleccionada
    private void Guardar()
    {
        string? validacion = ValidarFormulario();
        if(validacion is null){
            if (SeleccionadaEnLista is null)
            {
                gestor.CrearTransferencia(CccOrigenTxt.Text!.Trim(),CccDestinoTxt.Text!.Trim(),ImporteNum.Value!.Value,FechaPicker.SelectedDate!.Value,PeriodicaRadio.IsChecked!.Value);
                LimpiarFormulario();
            } else
            {
                gestor.ModificarTransferencia(SeleccionadaEnLista.Id_transferencia,CccOrigenTxt.Text!.Trim(),CccDestinoTxt.Text!.Trim(),ImporteNum.Value!.Value,FechaPicker.SelectedDate!.Value,PeriodicaRadio.IsChecked!.Value);
            }
            RefrescarLista();
        }
        else
        {
            EstadoTxt.Background = Brushes.Red;
            EstadoTxt.Text = validacion;
        }
    }

    // Elimina la transferencia seleccionada
    private void Eliminar()
    {
        if (SeleccionadaEnLista is not null)
        {
            gestor.EliminarTransferencia(SeleccionadaEnLista.Id_transferencia);
            RefrescarLista();
        }
    }

    // Sustituye el gestor por el guardado en el XML
    private void CargarXml()
    {
        if (File.Exists(RutaXml))
        {
            gestor = GestionTransferencias.CargarDeXML(RutaXml);
            RefrescarLista();
        } else
        {
            EstadoTxt.Background = Brushes.Red;
            EstadoTxt.Text = $"El archivo con nombre {RutaXml} no existe";
        }
    }

    // Guarda el gestor en el XML
    private void GuardarXml()
    {
        gestor.GuardarEnXML(RutaXml);
        EstadoTxt.Background = Brushes.Transparent;
        EstadoTxt.Text = $"El estado del gestor actual se ha guardado en {RutaXml}.";
    }
}
