using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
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
            TieneProductosAsociados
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

    // =====================================================================
    // Persistencia: todo el banco en un único XML (banco.xml)
    //   <banco>
    //     <clientes>…</clientes>  <Cuentas>…</Cuentas>
    //     <prestamos>…</prestamos>  <gestor_transferencias>…</gestor_transferencias>
    //   </banco>
    // Cada módulo sigue usando su propio formato; Banco solo los junta.
    // =====================================================================

    public const string ArchivoBanco = "banco.xml";

    /// <summary>Resultado de la carga inicial o del último guardado fallido (para mostrarlo en la UI).</summary>
    public string Estado { get; private set; } = "";

    // Mientras se generan los datos de ejemplo no se guarda tras cada operación
    private bool guardadoPausado = false;

    /// <summary>
    /// Se llama al arrancar la aplicación: carga banco.xml y, si aún no existe,
    /// importa los XML sueltos antiguos (clientes.xml, cuentas.xml…).
    /// </summary>
    public void Iniciar()
    {
        try
        {
            bool cargado = Cargar();

            // Datos de ejemplo: añade los que falten (sin guardar tras cada operación)
            guardadoPausado = true;
            int anadidos;
            try { anadidos = DatosEjemplo.Asegurar(this); }
            finally { guardadoPausado = false; }
            if (anadidos > 0) Guardar();

            Estado = (cargado ? $"Cargado {ArchivoBanco}" : $"Creado {ArchivoBanco}") +
                     $": {gestionBancaria.Count} cliente(s), {gestionCuentas.ObtenerTodas().Count} cuenta(s)" +
                     (anadidos > 0 ? $" ({anadidos} clientes de ejemplo anadidos)." : ".");
        }
        catch (Exception ex)
        {
            Estado = $"Error al cargar {ArchivoBanco}: {ex.Message}";
        }
    }

    /// <summary>Guarda sin lanzar excepciones (se llama tras cada cambio y al salir).</summary>
    public void Autoguardar()
    {
        if (guardadoPausado) return;
        try
        {
            Guardar();
        }
        catch (Exception ex)
        {
            Estado = $"Error al guardar {ArchivoBanco}: {ex.Message}";
        }
    }

    public void Guardar(string ruta = ArchivoBanco)
    {
        var raiz = new XElement("banco",
            SeccionDe(f => gestionBancaria.Guardar(f)),
            SeccionDe(f => PersistenciaCuentasXml.Guardar(gestionCuentas, f)),
            SeccionDe(f => gestionPrestamos.Guarda(f)),
            SeccionDe(f => gestionTransferencias.GuardarEnXML(f)));

        // Se escribe primero en un temporal para no dejar banco.xml a medias si algo falla
        string tmp = ruta + ".tmp";
        raiz.Save(tmp);
        File.Move(tmp, ruta, overwrite: true);
    }

    /// <summary>Carga banco.xml. Si no existe no hace nada y devuelve false.</summary>
    public bool Cargar(string ruta = ArchivoBanco)
    {
        if (!File.Exists(ruta)) return false;

        XElement raiz = XElement.Load(ruta);
        if (raiz.Name != "banco")
            throw new FormatException($"{ruta} no es un archivo del banco");

        // Orden importante: las cuentas necesitan los clientes, y préstamos/transferencias las cuentas
        CargarSeccion(raiz, "clientes", f => gestionBancaria.Cargar(f));
        CargarSeccion(raiz, "Cuentas", f => PersistenciaCuentasXml.Cargar(gestionCuentas, f));
        CargarSeccion(raiz, "prestamos", f => gestionPrestamos.Recupera(f));
        CargarSeccion(raiz, "gestor_transferencias", f => gestionTransferencias.Recuperar(f));
        return true;
    }

    // Guarda un módulo con su propio método en un temporal y devuelve su XML
    private static XElement SeccionDe(Action<string> guardar)
    {
        string tmp = Path.GetTempFileName();
        try
        {
            guardar(tmp);
            return XElement.Load(tmp);
        }
        finally
        {
            File.Delete(tmp);
        }
    }

    // Escribe una sección en un temporal y se la pasa al cargador del módulo
    private static void CargarSeccion(XElement raiz, string nombre, Action<string> cargar)
    {
        XElement? seccion = raiz.Element(nombre);
        if (seccion == null) return;

        string tmp = Path.GetTempFileName();
        try
        {
            new XDocument(seccion).Save(tmp);
            cargar(tmp);
        }
        finally
        {
            File.Delete(tmp);
        }
    }

    // Solo los préstamos impiden cerrar una cuenta: son una deuda pendiente.
    // Las transferencias son historial y se conservan aunque la cuenta se cierre.
    private bool TieneProductosAsociados(string ccc)
    {
        return gestionPrestamos.BuscaPorCuenta(ccc).Count > 0;
    }

    // =====================================================================
    // Operaciones que mueven dinero entre módulos.
    // La interfaz debe usar ESTOS métodos (no los de cada gestor por separado)
    // para que el saldo de las cuentas cambie.
    // =====================================================================

    // ---------------------------- Transferencias ----------------------------
    // El destino puede ser una cuenta de este banco o de otro banco (externa):
    // si es externa el dinero sale del origen y no entra en ninguna cuenta nuestra.

    /// <summary>Crea la transferencia y mueve el dinero.</summary>
    public void RealizarTransferencia(string origen, string destino, decimal importe,
                                      DateTime fecha, bool periodica = false,
                                      bool destinoExterno = false)
    {
        if (!existeCuenta(origen))
            throw new ArgumentException("La cuenta de origen no existe");
        ValidarDestino(origen, destino, destinoExterno);

        Aplicar(origen, destino, importe);                 // falla si no hay saldo
        try
        {
            gestionTransferencias.CrearTransferencia(origen, destino, importe, fecha, periodica, destinoExterno);
        }
        catch
        {
            Revertir(origen, destino, importe);
            throw;
        }
        Autoguardar();
    }

    /// <summary>Elimina la transferencia devolviendo el dinero al origen.</summary>
    public void AnularTransferencia(int id)
    {
        Transferencia t = gestionTransferencias.GetTransferencia(id);

        Revertir(t.CCC_Origen, t.CCC_Destino, t.Importe);  // falla si el destino ya no tiene ese saldo
        try
        {
            gestionTransferencias.EliminarTransferencia(id);
        }
        catch
        {
            ReaplicarSinRestricciones(t.CCC_Origen, t.CCC_Destino, t.Importe);
            throw;
        }
        Autoguardar();
    }

    /// <summary>Modifica destino, importe, fecha o tipo, recolocando el dinero.</summary>
    public void ModificarTransferencia(int id, string destino, decimal importe,
                                       DateTime fecha, bool periodica,
                                       bool destinoExterno = false)
    {
        Transferencia t = gestionTransferencias.GetTransferencia(id);
        ValidarDestino(t.CCC_Origen, destino, destinoExterno);

        // 1. Deshacemos la antigua
        Revertir(t.CCC_Origen, t.CCC_Destino, t.Importe);
        try
        {
            // 2. Aplicamos la nueva
            Aplicar(t.CCC_Origen, destino, importe);
            try
            {
                gestionTransferencias.ModificarTransferencia(id, null, destino, importe, fecha, periodica, destinoExterno);
            }
            catch
            {
                Revertir(t.CCC_Origen, destino, importe);
                throw;
            }
        }
        catch
        {
            // 3. Si algo falla, la antigua queda como estaba
            ReaplicarSinRestricciones(t.CCC_Origen, t.CCC_Destino, t.Importe);
            throw;
        }
        Autoguardar();
    }

    private void ValidarDestino(string origen, string destino, bool externo)
    {
        if (string.IsNullOrWhiteSpace(destino))
            throw new ArgumentException("Falta la cuenta de destino");
        if (origen == destino)
            throw new ArgumentException("Origen y destino son la misma cuenta");

        if (externo)
        {
            if (destino.Length != 20 || !destino.All(char.IsDigit))
                throw new ArgumentException("El CCC de destino debe tener 20 dígitos");
            if (existeCuenta(destino))
                throw new ArgumentException("Esa cuenta es de este banco: desmarca \"Cuenta de otro banco\"");
        }
        else if (!existeCuenta(destino))
        {
            throw new ArgumentException("La cuenta de destino no existe");
        }
    }

    // Sale del origen (respetando sus reglas) y entra en el destino si es de este banco
    private void Aplicar(string origen, string destino, decimal importe)
    {
        gestionCuentas.Retirar(origen, importe);
        if (!existeCuenta(destino)) return;
        try
        {
            gestionCuentas.Depositar(destino, importe);
        }
        catch
        {
            gestionCuentas.Depositar(origen, importe);
            throw;
        }
    }

    // Deshace Aplicar: lo que entró en el destino (si es nuestro) vuelve al origen
    private void Revertir(string origen, string destino, decimal importe)
    {
        if (existeCuenta(destino))
            gestionCuentas.RetirarPorAnulacion(destino, importe);   // falla si no queda saldo
        if (existeCuenta(origen))
            gestionCuentas.Depositar(origen, importe);
    }

    // Vuelve a dejar una transferencia aplicada tras un fallo (sin reglas de tipo de cuenta)
    private void ReaplicarSinRestricciones(string origen, string destino, decimal importe)
    {
        if (existeCuenta(origen))
            gestionCuentas.RetirarPorAnulacion(origen, importe);
        if (existeCuenta(destino))
            gestionCuentas.Depositar(destino, importe);
    }

    // ------------------------------- Préstamos -------------------------------

    /// <summary>Da de alta el préstamo e ingresa el importe pedido en la cuenta.</summary>
    public Prestamo ConcederPrestamo(TipoPrestamo tipo, string ccc, decimal importe,
                                     int cuotas, DateTime fecha)
    {
        Prestamo p = gestionPrestamos.Alta(tipo, ccc, importe, cuotas, fecha);
        try
        {
            gestionCuentas.Depositar(ccc, importe);
        }
        catch
        {
            gestionPrestamos.Baja(p.Id);
            throw;
        }
        Autoguardar();
        return p;
    }

    /// <summary>Modifica el préstamo y ajusta el saldo con la diferencia de importe.</summary>
    public void ModificarPrestamo(int id, decimal importe, int cuotas, DateTime fecha)
    {
        Prestamo p = gestionPrestamos.BuscaPorId(id)
            ?? throw new ArgumentException($"No existe ningún préstamo con id {id}");

        decimal diferencia = importe - p.ImportePedido;

        // Si se reduce, primero retiramos lo que sobra (falla si no hay saldo)
        if (diferencia < 0)
            gestionCuentas.RetirarPorAnulacion(p.Ccc, -diferencia);

        try
        {
            gestionPrestamos.Modifica(id, p.Ccc, importe, cuotas, fecha);
        }
        catch
        {
            if (diferencia < 0) gestionCuentas.Depositar(p.Ccc, -diferencia);
            throw;
        }

        if (diferencia > 0)
            gestionCuentas.Depositar(p.Ccc, diferencia);

        Autoguardar();
    }

    /// <summary>Cancela el préstamo: se retira de la cuenta el importe que se ingresó.</summary>
    public void CancelarPrestamo(int id)
    {
        Prestamo p = gestionPrestamos.BuscaPorId(id)
            ?? throw new ArgumentException($"No existe ningún préstamo con id {id}");

        if (existeCuenta(p.Ccc))
            gestionCuentas.RetirarPorAnulacion(p.Ccc, p.ImportePedido);   // falla si no hay saldo

        gestionPrestamos.Baja(id);
        Autoguardar();
    }
}
