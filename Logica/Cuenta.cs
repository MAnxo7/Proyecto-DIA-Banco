using System.Collections.ObjectModel;
using System.Data.Common;

namespace GestionCuentas;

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