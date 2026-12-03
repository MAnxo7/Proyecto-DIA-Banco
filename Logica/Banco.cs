using System;
using System.Linq;
using GestionBancaria;

namespace Logica;

public class Banco
{
    private static Banco? Instancia = null;

    public GestionClientes gestionBancaria { get; }
    public GestionCuentas gestionCuentas { get; }
    public GestionPrestamos gestionPrestamos { get; }
    public GestionTransferencias gestionTransferencias { get; }

    private Func<string, bool> existeCuenta;

    private Banco()
    {
        gestionBancaria = new(dni => gestionCuentas!.BuscarPorTitular(dni).Count > 0);

        gestionCuentas = new(
            dni => gestionBancaria.Existe(dni),
            ccc => TieneProductosAsociados(ccc)
        );

        existeCuenta = ccc => gestionCuentas.ExisteCuenta(ccc);

        gestionPrestamos = new(existeCuenta);
        gestionTransferencias = new(existeCuenta);
    }

    public static Banco getInstancia()
    {
        if (Instancia == null)
        {
            Instancia = new Banco();
        }

        return Instancia;
    }

    private bool TieneProductosAsociados(string ccc)
    {
        return gestionPrestamos.BuscaPorCuenta(ccc).Count > 0
            || gestionTransferencias.GetAllTransferencias()
                .Any(t => t.CCC_Origen == ccc ||
                          t.CCC_Destino == ccc);
    }

}
