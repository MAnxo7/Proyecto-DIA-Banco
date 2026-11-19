using System;
using System.Collections.Generic;
using System.Linq;

namespace GestionCuentas;

public class GestorCuenta
{
    private Dictionary<string, Cuenta> cuentas;

    public GestorCuenta()
    {
        cuentas = new Dictionary<string, Cuenta>();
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
        cuentas.Add(cuenta.CCC, cuenta);
    }

    public void EliminarCuenta(string ccc)
    {
        if (!cuentas.ContainsKey(ccc))
        {
            throw new InvalidOperationException("La cuenta no existe.");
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

    public decimal ConsultarSaldo(string ccc)
    {
        return ObtenerCuenta(ccc).Saldo;
    }

    public List<MovimientoCuenta> ObtenerMovimientos(string ccc)
    {
        Cuenta cuenta = ObtenerCuenta(ccc);
        return cuenta.Movimientos.ToList();
    }

    public decimal AplicarIntereses(string ccc)
    {
        Cuenta cuenta = ObtenerCuenta(ccc);

        return cuenta.AplicarInteresMensual();
    }
}

