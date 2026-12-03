using PROYECTO;

namespace Logica;
public class Banco
{
    private static Banco? Instancia = null;

    public GestionClientes gestionBancaria{get;}
    public GestionCuentas gestionCuentas{get;}
    public GestionPrestamos gestionPrestamos{get;}
    public GestionTransferencias  gestionTransferencias{get;}

    private Func<string, bool> existeCuenta;

    private Banco()
    {
        gestionBancaria = new(dni => gestionCuentas!.BuscarPorTitular(dni).Count > 0);
        gestionCuentas = new();
        gestionPrestamos = new();

        existeCuenta = (ccc) => gestionCuentas.ObtenerCuenta(ccc) is not null;
        gestionTransferencias = new(existeCuenta);
    }

    public static Banco getInstancia()
    {
        if (Instancia == null)
        {
            Instancia = new();
        } 

        return Instancia;
    }

}
