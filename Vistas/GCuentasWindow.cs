using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using GestionCuentas;

namespace PROYECTO;

public partial class GCuentasWindow : Window
{
    private GestorCuenta gestor;
    private ListBox tablaCuentas;
    private ListBox tablaMovimientos;

    private TextBox buscarCuenta;
    private TextBox rutaXml;
    private TextBox cccNuevo;
    private TextBox interesNuevo;
    private TextBox titularEditar;
    private TextBox titularesNuevos;
    private TextBox interesEditar;
    private TextBox importeOperacion;

    private ComboBox tipoNuevo;

    private Label estado;
    private Label detalleCuenta;

    public GCuentasWindow()
    {
        AvaloniaXamlLoader.Load(this);

        gestor = new GestorCuenta();

        //Obtener controles del AXAML
        tablaCuentas = this.FindControl<ListBox>("TablaCuentas")!;
        tablaMovimientos = this.FindControl<ListBox>("TablaMovimientos")!;

        buscarCuenta = this.FindControl<TextBox>("BuscarCuenta")!;
        rutaXml = this.FindControl<TextBox>("RutaXml")!;
        cccNuevo = this.FindControl<TextBox>("CccNuevo")!;
        titularesNuevos = this.FindControl<TextBox>("TitularesNuevos")!;
        interesNuevo = this.FindControl<TextBox>("InteresNuevo")!;
        titularEditar = this.FindControl<TextBox>("TitularEditar")!;
        interesEditar = this.FindControl<TextBox>("InteresEditar")!;
        importeOperacion = this.FindControl<TextBox>("ImporteOperacion")!;

        tipoNuevo = this.FindControl<ComboBox>("TipoNuevo")!;

        estado = this.FindControl<Label>("Estado")!;
        detalleCuenta = this.FindControl<Label>("DetalleCuenta")!;

        // Eventos de la tabla y del buscador
        tablaCuentas.SelectionChanged += (s, e) => MostrarDetalle();
        buscarCuenta.TextChanged += (s, e) => ActualizarTabla();

        // Eventos de los botones
        this.FindControl<Button>("BtCrear")!.Click +=
            (s, e) => Ejecutar(CrearCuenta);

        this.FindControl<Button>("BtEliminar")!.Click +=
            (s, e) => Ejecutar(EliminarCuenta);

        this.FindControl<Button>("BtAgregarTitular")!.Click +=
            (s, e) => Ejecutar(AgregarTitular);

        this.FindControl<Button>("BtEliminarTitular")!.Click +=
            (s, e) => Ejecutar(EliminarTitular);

        this.FindControl<Button>("BtModificarInteres")!.Click +=
            (s, e) => Ejecutar(ModificarInteres);

        this.FindControl<Button>("BtDepositar")!.Click +=
            (s, e) => Ejecutar(Depositar);

        this.FindControl<Button>("BtRetirar")!.Click +=
            (s, e) => Ejecutar(Retirar);

        this.FindControl<Button>("BtAplicarIntereses")!.Click +=
            (s, e) => Ejecutar(AplicarIntereses);

        this.FindControl<Button>("BtGuardar")!.Click +=
            (s, e) => Ejecutar(GuardarXml);

        this.FindControl<Button>("BtCargar")!.Click +=
            (s, e) => Ejecutar(CargarXml);

        ActualizarTabla();
    }

    //Ejecutar Op. y controlar errores
    private void Ejecutar(Action accion)
    {
        try
        {
            accion();
            ActualizarTabla();
        }
        catch (Exception ex)
        {
            estado.Content = "Error: " + ex.Message;
        }
    }

    //Actualizar tabla de cuentas
    private void ActualizarTabla()
    {
        string? cccSeleccionado =
            (tablaCuentas.SelectedItem as Cuenta)?.CCC;

        string filtro = buscarCuenta.Text?.Trim() ?? "";

        List<Cuenta> cuentas = gestor.ObtenerTodas()
            .Where(c => c.CCC.Contains(filtro))
            .OrderBy(c => c.CCC)
            .ToList();

        tablaCuentas.ItemsSource = cuentas;

        // Mantener la selección cuando se actualiza la tabla
        tablaCuentas.SelectedItem = cuentas
            .FirstOrDefault(c => c.CCC == cccSeleccionado);

        MostrarDetalle();
    }

    //Obtener la cuenta seleccionada
    private Cuenta ObtenerSeleccionada()
    {
        if (tablaCuentas.SelectedItem is not Cuenta cuenta)
        {
            throw new InvalidOperationException(
                "Debes seleccionar una cuenta");
        }

        return cuenta;
    }

    // Mostrar la información de la cuenta
    private void MostrarDetalle()
    {
        if (tablaCuentas.SelectedItem is not Cuenta cuenta)
        {
            detalleCuenta.Content = "Selecciona una cuenta de la tabla";
            tablaMovimientos.ItemsSource = null;
            return;
        }

        detalleCuenta.Content =
            "CCC: " + cuenta.CCC + "\n" +
            "Tipo: " + cuenta.Tipo + "\n" +
            "Saldo: " + cuenta.Saldo.ToString("N2") + " €\n" +
            "Fecha de apertura: " +
                cuenta.FechaApertura.ToString("dd/MM/yyyy") + "\n" +
            "Interés mensual: " + cuenta.InteresMensual + " %\n" +
            "Titulares: " + string.Join(", ", cuenta.Titulares);

        tablaMovimientos.ItemsSource = cuenta.Movimientos
            .OrderByDescending(m => m.Fecha)
            .ToList();
    }

    // Leer decimal de un textbox
    private decimal LeerDecimal(TextBox caja)
    {
        string texto = caja.Text?.Trim() ?? "";

        NumberStyles estilo =
            NumberStyles.AllowDecimalPoint |
            NumberStyles.AllowLeadingSign;

        if (decimal.TryParse(texto, estilo,
                             CultureInfo.CurrentCulture,
                             out decimal valor))
        {
            return valor;
        }

        if (decimal.TryParse(texto, estilo,
                             CultureInfo.InvariantCulture,
                             out valor))
        {
            return valor;
        }

        throw new ArgumentException(
            "Introduce un número decimal válido");
    }


    // Leer importe
    private decimal LeerImporte()
    {
        decimal importe = LeerDecimal(importeOperacion);

        if (importe <= 0 || decimal.Round(importe, 2) != importe)
        {
            throw new ArgumentException(
                "El importe debe ser positivo y tener como máximo dos decimales");
        }

        return importe;
    }

    //Crear una cuenta
    private void CrearCuenta()
    {
        string ccc = cccNuevo.Text?.Trim() ?? "";

        List<string> titulares = (titularesNuevos.Text ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries |
                        StringSplitOptions.TrimEntries)
            .ToList();

        string tipo =
            (tipoNuevo.SelectedItem as ComboBoxItem)?
            .Content?.ToString() ?? "";

        Cuenta cuenta;

        if (tipo == "Corriente")
        {
            cuenta = new CuentaCorriente(ccc, titulares);
        }
        else if (tipo == "Ahorro")
        {
            decimal interes = LeerDecimal(interesNuevo);

            cuenta = new CuentaAhorro(
                ccc, titulares, interes);
        }
        else if (tipo == "Vivienda")
        {
            decimal interes = LeerDecimal(interesNuevo);

            cuenta = new CuentaVivienda(
                ccc, titulares, interes);
        }
        else
        {
            throw new ArgumentException(
                "Selecciona un tipo de cuenta válido");
        }

        gestor.CrearCuenta(cuenta);

        cccNuevo.Text = "";
        titularesNuevos.Text = "";

        estado.Content = "Cuenta creada correctamente";
    }


    // Eliminar cuenta
    private void EliminarCuenta()
    {
        Cuenta cuenta = ObtenerSeleccionada();

        gestor.EliminarCuenta(cuenta.CCC);

        estado.Content = "Cuenta eliminada correctamente";
    }


    // Añadir un titular
    private void AgregarTitular()
    {
        Cuenta cuenta = ObtenerSeleccionada();

        string dni = titularEditar.Text?.Trim() ?? "";

        gestor.AgregarTitular(cuenta.CCC, dni);

        titularEditar.Text = "";

        estado.Content = "Titular añadido correctamente";
    }


    // Eliminar un titular
    private void EliminarTitular()
    {
        Cuenta cuenta = ObtenerSeleccionada();

        string dni = titularEditar.Text?.Trim() ?? "";

        gestor.EliminarTitular(cuenta.CCC, dni);

        titularEditar.Text = "";

        estado.Content = "Titular eliminado correctamente";
    }

    private void ModificarInteres()
    {
        Cuenta cuenta = ObtenerSeleccionada();

        decimal interes = LeerDecimal(interesEditar);

        gestor.ModificarInteres(cuenta.CCC, interes);

        interesEditar.Text = "";

        estado.Content = "Interés modificado correctamente";
    }


    // Realizar depósito
    private void Depositar()
    {
        Cuenta cuenta = ObtenerSeleccionada();

        decimal importe = LeerImporte();

        gestor.Depositar(cuenta.CCC, importe);

        importeOperacion.Text = "";

        estado.Content = "Depósito realizado correctamente";
    }


    // Realizar una retirada
    private void Retirar()
    {
        Cuenta cuenta = ObtenerSeleccionada();

        decimal importe = LeerImporte();

        gestor.Retirar(cuenta.CCC, importe);

        importeOperacion.Text = "";

        estado.Content = "Retirada realizada correctamente";
    }


    // Aplicar intereses mensuales
    private void AplicarIntereses()
    {
        Cuenta cuenta = ObtenerSeleccionada();

        decimal intereses = gestor.AplicarIntereses(cuenta.CCC);

        estado.Content =
            "Intereses aplicados: " +
            intereses.ToString("N2") + " €";
    }

    // Guardar cuentas en xml
    private void GuardarXml()
    {
        string ruta = rutaXml.Text?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(ruta))
        {
            throw new ArgumentException(
                "Debes indicar la ruta del archivo XML");
        }

        PersistenciaCuentasXml.Guardar(gestor, ruta);

        estado.Content = "Cuentas guardadas correctamente en " + ruta;
    }


    // Recuperar cuentas en xml
    private void CargarXml()
    {
        string ruta = rutaXml.Text?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(ruta))
        {
            throw new ArgumentException(
                "Debes indicar la ruta del archivo XML");
        }

        GestorCuenta gestorRecuperado =
            PersistenciaCuentasXml.Cargar(ruta);

        gestor = gestorRecuperado;

        estado.Content = "Cuentas recuperadas correctamente";
    }
}