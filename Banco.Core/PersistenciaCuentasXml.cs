using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace GestionCuentas;

public class PersistenciaCuentasXml
{
    public static void Guardar(GestorCuenta gestor, string ruta)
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

    public static GestorCuenta Cargar(string ruta)
    {
        XElement raiz = XElement.Load(ruta);

        if (raiz.Name != "Cuentas")
        {
            throw new FormatException("El archivo XML no es válido");
        }

        GestorCuenta gestor = new GestorCuenta();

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

            //añadir la cuenta al gestor
            gestor.CrearCuenta(cuenta);
        }
        return gestor;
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