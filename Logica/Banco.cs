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

    // --- Guardar y cargar ---
    // Todo se guarda en banco.xml. Cada gestor guarda su parte con su
    // propio formato y aquí solo las juntamos.

    public const string ArchivoBanco = "banco.xml";

    // Mensaje para la barra de estado: cómo fue la carga o si falló el guardado
    public string Estado { get; private set; } = "";

    // Para no guardar mil veces mientras se crean los datos de ejemplo
    private bool guardadoPausado = false;

    // Se llama al arrancar: carga banco.xml y añade los datos de ejemplo que falten
    public void Iniciar()
    {
        try
        {
            bool cargado = Cargar();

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

    // Se llama después de cada cambio y al cerrar. Si falla no lanza
    // la excepción, solo deja el error en Estado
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

        // Primero a un archivo temporal, así si falla no se queda banco.xml a medias
        string tmp = ruta + ".tmp";
        raiz.Save(tmp);
        File.Move(tmp, ruta, overwrite: true);
    }

    // Devuelve false si banco.xml no existe
    public bool Cargar(string ruta = ArchivoBanco)
    {
        if (!File.Exists(ruta)) return false;

        XElement raiz = XElement.Load(ruta);
        if (raiz.Name != "banco")
            throw new FormatException($"{ruta} no es un archivo del banco");

        // El orden importa: las cuentas necesitan que existan los clientes,
        // y los préstamos y transferencias necesitan las cuentas
        CargarSeccion(raiz, "clientes", f => gestionBancaria.Cargar(f));
        CargarSeccion(raiz, "Cuentas", f => PersistenciaCuentasXml.Cargar(gestionCuentas, f));
        CargarSeccion(raiz, "prestamos", f => gestionPrestamos.Recupera(f));
        CargarSeccion(raiz, "gestor_transferencias", f => gestionTransferencias.Recuperar(f));
        return true;
    }

    // Cada gestor solo sabe guardar en un archivo, así que lo guardamos
    // en uno temporal y lo volvemos a leer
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

    // Lo mismo al revés: escribimos su sección en un temporal para que la cargue el gestor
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

    // Una cuenta con préstamos no se puede cerrar porque queda deuda.
    // Las transferencias no cuentan, se quedan como historial.
    private bool TieneProductosAsociados(string ccc)
    {
        return gestionPrestamos.BuscaPorCuenta(ccc).Count > 0;
    }

    // --- Operaciones que mueven dinero ---
    // Las pantallas tienen que usar estos métodos y no los de cada gestor,
    // porque si no el saldo de las cuentas no cambia.
    // Para no dejar nada a medias primero comprobamos todo, luego hacemos
    // lo único que puede fallar y al final el resto.

    // --- Transferencias ---
    // Si el destino es de otro banco, el dinero sale del origen y no entra en ninguna cuenta nuestra

    public void RealizarTransferencia(string origen, string destino, decimal importe,
                                      DateTime fecha, bool periodica = false,
                                      bool destinoExterno = false)
    {
        if (!existeCuenta(origen))
            throw new ArgumentException("La cuenta de origen no existe");
        ValidarDestino(origen, destino, destinoExterno);

        Aplicar(origen, destino, importe);   // falla si no hay saldo o la cuenta no permite retiradas
        gestionTransferencias.CrearTransferencia(origen, destino, importe, fecha, periodica, destinoExterno);
        Autoguardar();
    }

    // Borra la transferencia y devuelve el dinero al origen
    public void AnularTransferencia(int id)
    {
        Transferencia t = gestionTransferencias.GetTransferencia(id);

        Revertir(t.CCC_Origen, t.CCC_Destino, t.Importe);   // falla si el destino ya no tiene ese dinero
        gestionTransferencias.EliminarTransferencia(id);
        Autoguardar();
    }

    // Deshace la transferencia antigua y aplica la nueva
    public void ModificarTransferencia(int id, string destino, decimal importe,
                                       DateTime fecha, bool periodica,
                                       bool destinoExterno = false)
    {
        Transferencia t = gestionTransferencias.GetTransferencia(id);
        ValidarDestino(t.CCC_Origen, destino, destinoExterno);

        // Al deshacer la antigua el origen recupera su importe, así que tiene
        // saldo + importe antiguo. El tipo no hace falta mirarlo: si la transferencia
        // existe es que el origen es corriente, y una cuenta no cambia de tipo.
        if (!existeCuenta(t.CCC_Origen))
            throw new InvalidOperationException("La cuenta de origen ya no existe");
        if (importe <= 0)
            throw new ArgumentException("El importe debe ser positivo");
        if (importe > gestionCuentas.ConsultarSaldo(t.CCC_Origen) + t.Importe)
            throw new InvalidOperationException("Saldo insuficiente");

        Revertir(t.CCC_Origen, t.CCC_Destino, t.Importe);   // falla si el destino ya no tiene ese dinero
        Aplicar(t.CCC_Origen, destino, importe);             // esto ya no falla, lo hemos comprobado arriba
        gestionTransferencias.ModificarTransferencia(id, null, destino, importe, fecha, periodica, destinoExterno);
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

    // Saca el dinero del origen y lo mete en el destino si es de este banco.
    // Solo puede fallar la retirada, y como va primero no deja nada a medias.
    private void Aplicar(string origen, string destino, decimal importe)
    {
        gestionCuentas.Retirar(origen, importe);
        if (existeCuenta(destino))
            gestionCuentas.Depositar(destino, importe);
    }

    // Lo contrario de Aplicar: el dinero vuelve del destino al origen.
    // Igual que antes, solo puede fallar la retirada y va primero.
    private void Revertir(string origen, string destino, decimal importe)
    {
        if (existeCuenta(destino))
            gestionCuentas.RetirarPorAnulacion(destino, importe);   // falla si no queda saldo
        if (existeCuenta(origen))
            gestionCuentas.Depositar(origen, importe);
    }

    // --- Préstamos ---

    // Da de alta el préstamo y mete el dinero en la cuenta
    public Prestamo ConcederPrestamo(TipoPrestamo tipo, string ccc, decimal importe,
                                     int cuotas, DateTime fecha)
    {
        Prestamo p = gestionPrestamos.Alta(tipo, ccc, importe, cuotas, fecha);   // aquí se valida todo (cuenta, importe y cuotas)
        gestionCuentas.Depositar(ccc, importe);
        Autoguardar();
        return p;
    }

    // Si cambia el importe, se ingresa o se retira la diferencia
    public void ModificarPrestamo(int id, decimal importe, int cuotas, DateTime fecha)
    {
        Prestamo p = gestionPrestamos.BuscaPorId(id)
            ?? throw new ArgumentException($"No existe ningún préstamo con id {id}");

        decimal diferencia = importe - p.ImportePedido;

        // si baja el importe hay que retirar la diferencia, así que miramos antes si hay saldo
        if (diferencia < 0 && gestionCuentas.ConsultarSaldo(p.Ccc) < -diferencia)
            throw new InvalidOperationException("Saldo insuficiente");

        gestionPrestamos.Modifica(id, p.Ccc, importe, cuotas, fecha);   // aquí se validan el importe y las cuotas

        if (diferencia < 0)
            gestionCuentas.RetirarPorAnulacion(p.Ccc, -diferencia);
        else if (diferencia > 0)
            gestionCuentas.Depositar(p.Ccc, diferencia);

        Autoguardar();
    }

    // Al cancelar se retira de la cuenta lo que se ingresó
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
