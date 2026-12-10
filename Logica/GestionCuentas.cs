using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Xml.Linq;

namespace Logica;

public class GestionCuentas
{
    private Dictionary<string, Cuenta> cuentas;

    private readonly Func<string, bool> existeCliente;
    private readonly Func<string, bool> tieneProductosAsociados;

    public GestionCuentas(Func<string, bool> existeCliente,
                          Func<string, bool> tieneProductosAsociados)
    {
        cuentas = new Dictionary<string, Cuenta>();

        this.existeCliente = existeCliente;
        this.tieneProductosAsociados = tieneProductosAsociados;
    }
    public void CrearCuenta(Cuenta cuenta)
    {
        if (cuenta == null)
        {
            throw new ArgumentException("Cuenta no válida");
        }

        if (cuentas.ContainsKey(cuenta.CCC))
        {
            throw new InvalidOperationException("Ya existe una cuenta con ese CCC");
        }

        foreach (string dni in cuenta.Titulares)
        {
            if (!existeCliente(dni))
            {
                throw new InvalidOperationException(
                    "No existe ningún cliente con el DNI " + dni);
            }
        }

        cuentas.Add(cuenta.CCC, cuenta);
    }

    public void EliminarCuenta(string ccc)
    {
        if (!cuentas.ContainsKey(ccc))
        {
            throw new InvalidOperationException("La cuenta no existe.");
        }

        if (tieneProductosAsociados(ccc))
        {
            throw new InvalidOperationException(
                "La cuenta tiene préstamos o transferencias asociados");
        }

        cuentas.Remove(ccc);
    }

    public Cuenta ObtenerCuenta(string ccc)
    {
        if (!cuentas.ContainsKey(ccc))
        {
            throw new InvalidOperationException("La cuenta no existe");
        }

        return cuentas[ccc];
    }

    public bool ExisteCuenta(string ccc)
    {
        return cuentas.ContainsKey(ccc);
    }

    public List<Cuenta> ObtenerTodas()
    {
        return cuentas.Values.ToList();
    }

    public List<Cuenta> BuscarPorTitular(string dni)
    {
        if (string.IsNullOrWhiteSpace(dni))
        {
            throw new ArgumentException("DNI no válido.");
        }

        dni = dni.Trim().ToUpperInvariant();

        return cuentas.Values.Where(c => c.Titulares.Contains(dni)).ToList();
    }

    public void ModificarInteres(string ccc, decimal interes)
    {
        Cuenta cuenta = ObtenerCuenta(ccc);
        cuenta.ModificarInteres(interes);
    }

    public void AgregarTitular(string ccc, string dni)
    {
        Cuenta cuenta = ObtenerCuenta(ccc);

        if (string.IsNullOrWhiteSpace(dni))
        {
            throw new ArgumentException("DNI no válido");
        }

        dni = dni.Trim().ToUpperInvariant();

        if (!existeCliente(dni))
        {
            throw new InvalidOperationException(
                "No existe ningún cliente con el DNI " + dni);
        }

        cuenta.AgregarTitular(dni);
    }

    public void EliminarTitular(string ccc, string dni)
    {
        Cuenta cuenta = ObtenerCuenta(ccc);
        cuenta.EliminarTitular(dni);
    }

    public void Depositar(string ccc, decimal importe)
    {
        Cuenta cuenta = ObtenerCuenta(ccc);
        cuenta.Depositar(importe);
    }

    public void Retirar(string ccc, decimal importe)
    {
        Cuenta cuenta = ObtenerCuenta(ccc);
        cuenta.Retirar(importe);
    }

    // Para deshacer operaciones (anular transferencias o préstamos):
    // retira aunque el tipo de cuenta no permita retiradas normales.
    internal void RetirarPorAnulacion(string ccc, decimal importe)
    {
        Cuenta cuenta = ObtenerCuenta(ccc);
        cuenta.RetirarPorAnulacion(importe);
    }

    public decimal ConsultarSaldo(string ccc)
    {
        return ObtenerCuenta(ccc).Saldo;
    }

    public decimal AplicarIntereses(string ccc)
    {
        Cuenta cuenta = ObtenerCuenta(ccc);

        return cuenta.AplicarInteresMensual();
    }

    public List<MovimientoCuenta> ObtenerMovimientos(string ccc)
    {
        Cuenta cuenta = ObtenerCuenta(ccc);
        return cuenta.Movimientos.ToList();
    }

    internal void RestaurarCuentas(List<Cuenta> cuentasGuardadas)
    {
        Dictionary<string, Cuenta> recuperadas =
            new Dictionary<string, Cuenta>();

        foreach (Cuenta cuenta in cuentasGuardadas)
        {
            if (recuperadas.ContainsKey(cuenta.CCC))
            {
                throw new FormatException("CCC duplicado en el XML");
            }

            foreach (string dni in cuenta.Titulares)
            {
                if (!existeCliente(dni))
                {
                    throw new InvalidOperationException(
                        "No existe ningún cliente con el DNI " + dni);
                }
            }

            recuperadas.Add(cuenta.CCC, cuenta);
        }

        foreach (string ccc in cuentas.Keys)
        {
            if (!recuperadas.ContainsKey(ccc) &&
                tieneProductosAsociados(ccc))
            {
                throw new InvalidOperationException(
                    "La cuenta " + ccc + " tiene productos asociados");
            }
        }

        cuentas = recuperadas;
    }
}

public class PersistenciaCuentasXml
{
    public static void Guardar(GestionCuentas gestor, string ruta)
    {
        XElement raiz = new XElement("Cuentas");

        foreach (Cuenta cuenta in gestor.ObtenerTodas())
        {
            XElement nodoCuenta = new XElement("Cuenta", new XElement("CCC", cuenta.CCC), new XElement("Tipo", cuenta.Tipo),
                                               new XElement("Saldo", cuenta.Saldo), new XElement("FechaApertura", cuenta.FechaApertura),
                                               new XElement("InteresMensual", cuenta.InteresMensual), new XElement("UltimoMesInteres", cuenta.UltimoMesInteres));

            //guardar los titulares de la cuenta
            XElement nodoTitulares = new XElement("Titulares");
            foreach (string dni in cuenta.Titulares)
            {
                nodoTitulares.Add(new XElement("Titular", dni));
            }
            nodoCuenta.Add(nodoTitulares);

            //guardar los movimientos de la cuenta
            XElement nodoMovimientos = new XElement("Movimientos");
            foreach (MovimientoCuenta movimientoCuenta in cuenta.Movimientos)
            {
                XElement nodoMovimiento = new XElement("Movimiento", new XElement("Tipo", movimientoCuenta.Tipo), new XElement("Importe", movimientoCuenta.Importe),
                                                       new XElement("Fecha", movimientoCuenta.Fecha));
                nodoMovimientos.Add(nodoMovimiento);
            }

            nodoCuenta.Add(nodoMovimientos);
            raiz.Add(nodoCuenta);
        }
        raiz.Save(ruta);
    }

    public static void Cargar(GestionCuentas gestor, string ruta)
    {
        XElement raiz = XElement.Load(ruta);

        if (raiz.Name != "Cuentas")
        {
            throw new FormatException("El archivo XML no es válido");
        }

        List<Cuenta> cuentasGuardadas = new List<Cuenta>();

        foreach (XElement nodoCuenta in raiz.Elements("Cuenta"))
        {
            string ccc = LeerElemento(nodoCuenta, "CCC").Value;
            string tipo = LeerElemento(nodoCuenta, "Tipo").Value;
            decimal saldo = (decimal)LeerElemento(nodoCuenta, "Saldo");
            decimal interes = (decimal)LeerElemento(nodoCuenta, "InteresMensual");
            DateTime fechaApertura = (DateTime)LeerElemento(nodoCuenta, "FechaApertura");

            //recuperar la fecha del ultimo interes
            DateTime? ultimoMesInteres = null;
            XElement? nodoUltimoMes = nodoCuenta.Element("UltimoMesInteres");
            if (nodoUltimoMes != null && !string.IsNullOrWhiteSpace(nodoUltimoMes.Value))
            {
                ultimoMesInteres = (DateTime)nodoUltimoMes;
            }

            //recuperar titulares
            List<string> titulares = new List<string>();
            XElement nodoTitulares = LeerElemento(nodoCuenta, "Titulares");
            foreach (XElement titular in nodoTitulares.Elements())
            {
                titulares.Add(titular.Value);
            }

            //crear la cuenta que corresponda
            Cuenta cuenta;
            if (tipo == "Corriente")
            {
                if (interes != 0)
                {
                    throw new FormatException("Una cuenta corriente no puede tener intereses");
                }

                cuenta = new CuentaCorriente(ccc, titulares, fechaApertura);
            }
            else if (tipo == "Vivienda")
            {
                cuenta = new CuentaVivienda(ccc, titulares, interes, fechaApertura);
            }
            else if (tipo == "Ahorro")
            {
                cuenta = new CuentaAhorro(
                    ccc, titulares, interes, fechaApertura);
            }
            else
            {
                throw new FormatException("Tipo de cuenta desconocido: " + tipo);
            }

            //recuperar movimientos
            List<MovimientoCuenta> movimientos = new List<MovimientoCuenta>();
            XElement nodoMovimientos = LeerElemento(nodoCuenta, "Movimientos");
            foreach (XElement nodoMovimiento in nodoMovimientos.Elements("Movimiento"))
            {
                string tipoMovimiento = LeerElemento(nodoMovimiento, "Tipo").Value;
                decimal importe = (decimal)LeerElemento(nodoMovimiento, "Importe");
                DateTime fechaMovimiento = (DateTime)LeerElemento(nodoMovimiento, "Fecha");
                MovimientoCuenta movimiento = new MovimientoCuenta(tipoMovimiento, importe, fechaMovimiento);
                movimientos.Add(movimiento);
            }

            //restaurar el saldo
            cuenta.RestaurarDatos(saldo, ultimoMesInteres, movimientos);

            //añadir la cuenta a la lista
            cuentasGuardadas.Add(cuenta);
        }

        gestor.RestaurarCuentas(cuentasGuardadas);
    }

    //Obtener un elemento obligatorio del XML
    private static XElement LeerElemento(XElement padre, string nombre)
    {
        XElement? elemento = padre.Element(nombre);

        if (elemento == null)
        {
            throw new FormatException("Falta el elemento " + nombre + " en el XML");
        }
        return elemento;
    }

}


public abstract class Cuenta
{
    public string CCC { get; private set; }
    public abstract string Tipo { get; }
    public decimal Saldo { get; private set; }
    public DateTime FechaApertura { get; private set; }
    public decimal InteresMensual { get; protected set; }
    public DateTime? UltimoMesInteres { get; private set; }

    private readonly List<string> titulares;
    private readonly List<MovimientoCuenta> movimientos;

    public ReadOnlyCollection<string> Titulares
    {
        get { return titulares.AsReadOnly(); }
    }

    public ReadOnlyCollection<MovimientoCuenta> Movimientos
    {
        get { return movimientos.AsReadOnly(); }
    }

    public Cuenta(string ccc, List<string> titulares,
                  DateTime? fechaApertura = null)
    {
        if (ccc == null || ccc.Length != 20 || !ccc.All(c => c >= '0' && c <= '9'))
        {
            throw new ArgumentException("El CCC debe tener 20 dígitos");
        }
        if (titulares == null || titulares.Count == 0)
        {
            throw new ArgumentException("La cuenta debe tener al menos un titular");
        }
        CCC = ccc;
        Saldo = 0;
        FechaApertura = fechaApertura ?? DateTime.Now;
        InteresMensual = 0;

        this.titulares = new List<string>();
        movimientos = new List<MovimientoCuenta>();

        foreach (string dni in titulares)
        {
            AgregarTitular(dni);
        }
    }

    public void Depositar(decimal importe)
    {
        if (importe <= 0)
        {
            throw new ArgumentException("El importe debe ser positivo");
        }

        Saldo += importe;

        movimientos.Add(new MovimientoCuenta("Deposito", importe));
    }

    public virtual void Retirar(decimal importe)
    {
        throw new InvalidOperationException("Esta cuenta no permite retiradas");
    }

    internal void RetirarPorAnulacion(decimal importe)
    {
        RealizarRetirada(importe);
    }

    protected void RealizarRetirada(decimal importe)
    {
        if (importe <= 0)
        {
            throw new ArgumentException("El importe debe ser positivo");
        }
        if (importe > Saldo)
        {
            throw new InvalidOperationException("Saldo insuficiente");
        }

        Saldo -= importe;

        movimientos.Add(new MovimientoCuenta("Retirada", importe));
    }

    public void AgregarTitular(string dni)
    {
        if (string.IsNullOrWhiteSpace(dni))
        {
            throw new ArgumentException("DNI no valido");
        }

        dni = dni.Trim().ToUpperInvariant();

        if (titulares.Contains(dni))
        {
            throw new InvalidOperationException("El titular ya existe en la cuenta");
        }

        titulares.Add(dni);
    }

    public void EliminarTitular(string dni)
    {
        if (string.IsNullOrWhiteSpace(dni))
        {
            throw new ArgumentException("DNI no válido");
        }

        dni = dni.Trim().ToUpperInvariant();

        if (!titulares.Contains(dni))
        {
            throw new InvalidOperationException("El titular no pertenece a la cuenta");
        }

        if (titulares.Count == 1)
        {
            throw new InvalidOperationException("La cuenta debe tener al menos un titular");
        }

        titulares.Remove(dni);
    }

    public virtual void ModificarInteres(decimal interes)
    {
        throw new InvalidOperationException("Esta cuenta no tiene inteereses");
    }

    public decimal AplicarInteresMensual()
    {
        //Las corrientes no tienen intereses
        if (InteresMensual == 0)
        {
            return 0;
        }

        //Obtener el mes actual
        DateTime mesActual = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);

        //Comprobar que la cuenta ya estava abierta
        if (FechaApertura > DateTime.Now)
        {
            throw new InvalidOperationException("La cuenta todavía no estaba abierta");
        }

        //COmprobar que no se hayan aplicado los intereses este mes
        if (UltimoMesInteres != null && UltimoMesInteres >= mesActual)
        {
            throw new InvalidOperationException("Los intereses de este mes ya se han aplicado");
        }

        //Calcular los intereses
        decimal intereses = Math.Round(Saldo * InteresMensual / 100m, 2);

        //Añadir los intereses al saldo
        if (intereses > 0)
        {
            Saldo += intereses;

            movimientos.Add(new MovimientoCuenta("Interes", intereses));
        }

        // Registrar el mes en el que se aplicaron
        UltimoMesInteres = mesActual;

        return intereses;
    }

    internal void RestaurarDatos(decimal saldo, DateTime? ultimoMesInteres, List<MovimientoCuenta> movimientosGuardados)
    {
        if (saldo < 0)
        {
            throw new ArgumentException("El saldo no puede ser negativo");
        }
        if (movimientosGuardados == null)
        {
            throw new ArgumentException("Movimientos no validos");
        }
        Saldo = saldo;
        UltimoMesInteres = ultimoMesInteres;
        movimientos.Clear();
        movimientos.AddRange(movimientosGuardados);
    }

}

public class CuentaCorriente : Cuenta
{

    public override string Tipo
    {
        get { return "Corriente"; }
    }
    public CuentaCorriente(string ccc, List<string> titulares,
                              DateTime? fechaApertura = null)
                           : base(ccc, titulares, fechaApertura)
    {

    }

    public override void Retirar(decimal importe)
    {
        RealizarRetirada(importe);
    }
}

public class CuentaAhorro : Cuenta
{
    public override string Tipo
    {
        get { return "Ahorro"; }
    }

    public CuentaAhorro(string ccc, List<string> titulares, decimal interes,
                        DateTime? fechaApertura = null)
                        : base(ccc, titulares, fechaApertura)
    {
        ModificarInteres(interes);
    }

    public override void ModificarInteres(decimal interes)
    {
        if (interes <= 0)
        {
            throw new ArgumentException("El interés debe ser positivo");
        }

        InteresMensual = interes;
    }
}

public class CuentaVivienda : Cuenta
{
    public override string Tipo
    {
        get { return "Vivienda"; }
    }

    public CuentaVivienda(string ccc, List<string> titulares, decimal interes,
                          DateTime? fechaApertura = null)
                          : base(ccc, titulares, fechaApertura)
    {
        ModificarInteres(interes);
    }

    public override void ModificarInteres(decimal interes)
    {
        if (interes <= 0)
        {
            throw new ArgumentException("El interés debe ser positivo");
        }

        InteresMensual = interes;
    }
}

public class MovimientoCuenta
{
    public string Tipo { get; private set; }
    public decimal Importe { get; private set; }
    public DateTime Fecha { get; private set; }

    public MovimientoCuenta(string tipo, decimal importe,
                            DateTime? fecha = null)
    {
        if (tipo != "Deposito" && tipo != "Retirada" && tipo != "Interes")
        {
            throw new ArgumentException("Tipo de movimiento no válido");
        }

        if (importe <= 0)
        {
            throw new ArgumentException("El importe debe ser positivo");
        }

        Tipo = tipo;
        Importe = importe;
        Fecha = fecha ?? DateTime.Now;
    }
}
