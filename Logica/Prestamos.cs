// Prestamos.cs - Parte de préstamos (David Mariño Rey).
//
// Todo en un solo archivo:
//   1. Modelo: Prestamo (abstracta), PrestamoConsumo y PrestamoVivienda.
//   2. GestionPrestamos: altas, bajas, modificaciones, consultas y guardado en XML.
//   3. MenuPrestamos: menú de consola.
//   4. PruebaPrestamos: un Main solo para probar esta parte por separado.
//
// Desde el Main común basta con llamar a: MenuPrestamos.Ejecuta();

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace GestionBancaria;

// ===================================================================
// 1. MODELO
//    Un préstamo siempre va asociado a una cuenta (CCC). Hay dos tipos:
//      - Consumo:  8 % de costes, de 12 a 120 cuotas.
//      - Vivienda: 5 % de costes, de 12 a 360 cuotas (30 años).
// ===================================================================

/// <summary>Tipos de préstamo que ofrece el banco.</summary>
public enum TipoPrestamo
{
    Consumo,
    Vivienda
}

/// <summary>
/// Préstamo genérico. Guarda el importe pedido y el número de cuotas;
/// el importe total y la cuota se calculan a partir de ellos, así que
/// nunca pueden quedar desactualizados.
/// </summary>
public abstract class Prestamo
{
    public const int MinCuotas = 12;
    public const int LongitudCcc = 20;
    public const string FormatoFecha = "dd/MM/yyyy";

    private static readonly NumberFormatInfo FormatoEuros = new NumberFormatInfo
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = "."
    };

    protected Prestamo(int id, string ccc, decimal importePedido, int numCuotas, DateTime fecha)
    {
        Id = id;

        // Modifica valida todos los datos. Usa Tipo y MaxCuotas, que en C# ya
        // devuelven el valor de la clase hija aunque estemos en este constructor.
        Modifica(ccc, importePedido, numCuotas, fecha);
    }

    public int Id { get; }
    public string Ccc { get; private set; }
    public decimal ImportePedido { get; private set; }
    public int NumCuotas { get; private set; }
    public DateTime Fecha { get; private set; }

    // Lo que cambia según el tipo de préstamo: cada clase hija lo redefine.
    public abstract TipoPrestamo Tipo { get; }
    public abstract decimal PorcentajeCostes { get; }   // 0.08 = 8 %
    public abstract int MaxCuotas { get; }

    /// <summary>"consumo" o "vivienda", para los mensajes.</summary>
    public string NombreTipo => Tipo.ToString().ToLowerInvariant();

    /// <summary>Importe pedido más los costes. Ej.: 10000 al consumo -> 10000 * 1.08 = 10800.</summary>
    public decimal ImporteTotal => RedondeaCentimos(ImportePedido * (1 + PorcentajeCostes));

    /// <summary>Importe total dividido entre el número de cuotas.</summary>
    public decimal Cuota => RedondeaCentimos(ImporteTotal / NumCuotas);

    /// <summary>
    /// Cambia los datos que se pueden modificar (el id y el tipo no).
    /// Primero lo valida todo: si algo está mal, lanza ArgumentException y no cambia nada.
    /// </summary>
    [MemberNotNull(nameof(Ccc))]
    public void Modifica(string ccc, decimal importePedido, int numCuotas, DateTime fecha)
    {
        if (!EsCccValido(ccc))
        {
            throw new ArgumentException($"El CCC tiene que tener {LongitudCcc} dígitos.");
        }

        if (importePedido <= 0)
        {
            throw new ArgumentException("El importe pedido tiene que ser mayor que 0.");
        }

        if (numCuotas < MinCuotas || numCuotas > MaxCuotas)
        {
            throw new ArgumentException(
                $"Un préstamo de {NombreTipo} admite entre {MinCuotas} y {MaxCuotas} cuotas.");
        }

        Ccc = ccc;
        ImportePedido = importePedido;
        NumCuotas = numCuotas;
        Fecha = fecha.Date;
    }

    public override string ToString()
    {
        return $"[{Id}] {Tipo} | CCC {Ccc} | {Fecha.ToString(FormatoFecha, CultureInfo.InvariantCulture)}"
             + $" | Pedido: {Euros(ImportePedido)} | Total: {Euros(ImporteTotal)}"
             + $" | {NumCuotas} cuotas de {Euros(Cuota)}";
    }

    /// <summary>Un CCC válido son exactamente 20 dígitos.</summary>
    public static bool EsCccValido(string ccc)
    {
        return ccc != null
            && ccc.Length == LongitudCcc
            && ccc.All(c => c >= '0' && c <= '9');
    }

    /// <summary>Crea un préstamo del tipo indicado.</summary>
    public static Prestamo Crea(TipoPrestamo tipo, int id, string ccc, //static por q prestamos no existe aún.
                                decimal importePedido, int numCuotas, DateTime fecha)
    {
        return tipo switch
        {
            TipoPrestamo.Consumo => new PrestamoConsumo(id, ccc, importePedido, numCuotas, fecha),
            TipoPrestamo.Vivienda => new PrestamoVivienda(id, ccc, importePedido, numCuotas, fecha),
            _ => throw new ArgumentException($"Tipo de préstamo desconocido: {tipo}")
        };
    }

    /// <summary>Máximo de cuotas de un tipo, para poder pedirlo antes de crear el préstamo.</summary>
    public static int MaxCuotasDe(TipoPrestamo tipo)
    {
        return tipo switch
        {
            TipoPrestamo.Consumo => PrestamoConsumo.MaximoCuotas,
            TipoPrestamo.Vivienda => PrestamoVivienda.MaximoCuotas,
            _ => throw new ArgumentException($"Tipo de préstamo desconocido: {tipo}")
        };
    }

    /// <summary>Formato español: 10800 -> "10.800,00 EUR".</summary>
    public static string Euros(decimal importe)
    {
        return importe.ToString("N2", FormatoEuros) + " EUR";
    }

    /// <summary>Redondeo normal a céntimos: 0,525 -> 0,53 (Math.Round por defecto daría 0,52).</summary>
    private static decimal RedondeaCentimos(decimal importe)
    {
        return Math.Round(importe, 2, MidpointRounding.AwayFromZero);
    }
}

/// <summary>Préstamo al consumo: 8 % de costes, de 12 a 120 cuotas.</summary>
public sealed class PrestamoConsumo : Prestamo //sealed por q ya la clase no se puede heredar (es la final)
{
    public const int MaximoCuotas = 120;

    public PrestamoConsumo(int id, string ccc, decimal importePedido, int numCuotas, DateTime fecha)
        : base(id, ccc, importePedido, numCuotas, fecha)
    {
    }

    public override TipoPrestamo Tipo => TipoPrestamo.Consumo;
    public override decimal PorcentajeCostes => 0.08m;
    public override int MaxCuotas => MaximoCuotas;
}

/// <summary>Préstamo de vivienda: 5 % de costes, hasta 30 años (360 cuotas).</summary>
public sealed class PrestamoVivienda : Prestamo //sealed por q ya la clase no se puede heredar (es la final)
{
    public const int MaximoCuotas = 360;

    public PrestamoVivienda(int id, string ccc, decimal importePedido, int numCuotas, DateTime fecha)
        : base(id, ccc, importePedido, numCuotas, fecha)
    {
    }

    public override TipoPrestamo Tipo => TipoPrestamo.Vivienda;
    public override decimal PorcentajeCostes => 0.05m;
    public override int MaxCuotas => MaximoCuotas;
}

// ===================================================================
// 2. GESTIÓN: altas, bajas, modificaciones y consultas,
//    y salvaguarda y recuperación en XML (con LINQ to XML).
// ===================================================================

public class GestionPrestamos
{
    // En el XML la fecha va en formato ISO, para que no dependa del idioma del ordenador.
    private const string FormatoFechaXml = "yyyy-MM-dd";

    private readonly List<Prestamo> prestamos = new List<Prestamo>();
    private readonly Func<string, bool> existeCuenta;
    private int siguienteId = 1;

    /// <summary>Crea la gestión de préstamos.</summary>
    /// <param name="existeCuenta">
    /// Dice si existe una cuenta con ese CCC. En esta entrega todavía no está el módulo
    /// de cuentas, así que si no se pasa nada se acepta cualquier CCC de 20 dígitos.
    /// Al unir el proyecto bastará con pasar algo como: ccc => gestionCuentas.Existe(ccc)
    /// </param>
    public GestionPrestamos(Func<string, bool>? existeCuenta = null)
    {
        this.existeCuenta = existeCuenta ?? (ccc => true);
    }

    /// <summary>Todos los préstamos, en orden de alta (solo lectura).</summary>
    public IReadOnlyList<Prestamo> Todos => prestamos.AsReadOnly();

    // ---------- Altas, bajas y modificaciones ----------

    /// <summary>Da de alta un préstamo nuevo con un id único y lo devuelve.</summary>
    public Prestamo Alta(TipoPrestamo tipo, string ccc, decimal importePedido, int numCuotas, DateTime fecha)
    {
        CompruebaCuenta(ccc);

        Prestamo prestamo = Prestamo.Crea(tipo, siguienteId, ccc, importePedido, numCuotas, fecha);
        prestamos.Add(prestamo);
        siguienteId++;

        return prestamo;
    }

    /// <summary>Da de baja el préstamo con ese id. Devuelve false si no existía.</summary>
    public bool Baja(int id)
    {
        return prestamos.RemoveAll(p => p.Id == id) > 0;
    }

    /// <summary>Modifica un préstamo (el id y el tipo no se pueden cambiar).</summary>
    public void Modifica(int id, string ccc, decimal importePedido, int numCuotas, DateTime fecha)
    {
        Prestamo prestamo = BuscaPorId(id)
            ?? throw new ArgumentException($"No existe ningún préstamo con id {id}.");

        CompruebaCuenta(ccc);
        prestamo.Modifica(ccc, importePedido, numCuotas, fecha);
    }

    // ---------- Consultas ----------

    /// <summary>El préstamo con ese id, o null si no existe.</summary>
    public Prestamo? BuscaPorId(int id)
    {
        return prestamos.FirstOrDefault(p => p.Id == id);
    }

    /// <summary>Los préstamos de una cuenta, del más antiguo al más reciente.</summary>
    public List<Prestamo> BuscaPorCuenta(string ccc)
    {
        return (from p in prestamos
                where p.Ccc == ccc
                orderby p.Fecha
                select p).ToList();
    }

    // ---------- Salvaguarda y recuperación ----------

    /// <summary>Guarda todos los préstamos en un archivo XML.</summary>
    public void Guarda(string archivo)
    {
        var raiz = new XElement("prestamos",
            new XAttribute("siguienteId", siguienteId),
            from p in prestamos
            select new XElement("prestamo",
                new XAttribute("id", p.Id),
                new XAttribute("tipo", p.Tipo),
                new XElement("ccc", p.Ccc),
                new XElement("importePedido", p.ImportePedido),
                new XElement("numCuotas", p.NumCuotas),
                new XElement("fecha", p.Fecha.ToString(FormatoFechaXml, CultureInfo.InvariantCulture))));

        raiz.Save(archivo);
    }

    /// <summary>
    /// Recupera los préstamos de un archivo XML y sustituye a los que hubiera.
    /// Si el archivo tiene algún error, lanza una excepción y no cambia nada.
    /// </summary>
    public void Recupera(string archivo)
    {
        XElement raiz = XElement.Load(archivo);

        if (raiz.Name != "prestamos")
        {
            throw new FormatException($"{archivo} no es un archivo de préstamos.");
        }

        List<Prestamo> leidos =
            (from el in raiz.Elements("prestamo")
             select Prestamo.Crea(
                 Enum.Parse<TipoPrestamo>((string) el.Attribute("tipo")!),
                 (int) el.Attribute("id")!,
                 (string) el.Element("ccc")!,
                 (decimal) el.Element("importePedido")!,
                 (int) el.Element("numCuotas")!,
                 DateTime.ParseExact((string) el.Element("fecha")!, FormatoFechaXml,
                                     CultureInfo.InvariantCulture)))
            .ToList();

        if (leidos.GroupBy(p => p.Id).Any(grupo => grupo.Count() > 1))
        {
            throw new FormatException($"{archivo} tiene préstamos con el id repetido.");
        }

        prestamos.Clear();
        prestamos.AddRange(leidos);

        // El siguiente id se guarda para no reutilizar el de un préstamo borrado.
        int mayorId = prestamos.Count == 0 ? 0 : prestamos.Max(p => p.Id);
        siguienteId = Math.Max((int?) raiz.Attribute("siguienteId") ?? 1, mayorId + 1);
    }

    /// <summary>Comprueba que el CCC tiene buen formato y que la cuenta existe.</summary>
    private void CompruebaCuenta(string ccc)
    {
        if (!Prestamo.EsCccValido(ccc))
        {
            throw new ArgumentException($"El CCC tiene que tener {Prestamo.LongitudCcc} dígitos.");
        }

        if (!existeCuenta(ccc))
        {
            throw new ArgumentException($"No existe ninguna cuenta con el CCC {ccc}.");
        }
    }
}

// ===================================================================
// 3. MENÚ DE CONSOLA
// ===================================================================

public class MenuPrestamos
{
    public const string ArchivoPrestamos = "prestamos.xml";

    // Solo cifras y, como mucho, dos decimales con coma o punto: 10000, 10000,50, 10000.5
    private static readonly Regex PatronImporte = new Regex(@"^[0-9]{1,12}([.,][0-9]{1,2})?$");

    private readonly GestionPrestamos gestion;

    public MenuPrestamos(GestionPrestamos gestion)
    {
        this.gestion = gestion;
    }

    /// <summary>
    /// Arranca la parte de préstamos: recupera los préstamos de prestamos.xml,
    /// muestra el menú y los vuelve a guardar al salir.
    /// Es lo único que tiene que llamar el Main.
    /// </summary>
    public static void Ejecuta()
    {
        var gestion = new GestionPrestamos();

        if (File.Exists(ArchivoPrestamos))
        {
            try
            {
                gestion.Recupera(ArchivoPrestamos);
            }
            catch (Exception ex)
            {
                // No seguimos, para no sobrescribir el archivo al salir.
                Console.WriteLine($"No se ha podido leer {ArchivoPrestamos}: {ex.Message}");
                Console.WriteLine("Revisa el archivo (o bórralo) y vuelve a arrancar el programa.");
                return;
            }
        }

        Console.WriteLine($"Préstamos cargados: {gestion.Todos.Count}");

        new MenuPrestamos(gestion).MuestraMenu();

        gestion.Guarda(ArchivoPrestamos);
        Console.WriteLine($"Préstamos guardados en {Path.GetFullPath(ArchivoPrestamos)}");
    }

    /// <summary>Muestra el menú hasta que se elige salir.</summary>
    public void MuestraMenu()
    {
        try
        {
            int opcion;

            do
            {
                MuestraOpciones();
                opcion = LeeEntero("Opción: ");

                try
                {
                    EjecutaOpcion(opcion);
                }
                catch (ArgumentException ex)
                {
                    Console.WriteLine("No se ha podido hacer: " + ex.Message);
                }
            }
            while (opcion != 0);
        }
        catch (EndOfStreamException)
        {
            // Se acabó la entrada (Ctrl+D / Ctrl+Z): se sale igual que con la opción 0.
        }
    }

    private static void MuestraOpciones()
    {
        Console.WriteLine();
        Console.WriteLine("=== GESTIÓN DE PRÉSTAMOS ===");
        Console.WriteLine("1. Alta de préstamo");
        Console.WriteLine("2. Baja de préstamo");
        Console.WriteLine("3. Modificar préstamo");
        Console.WriteLine("4. Consultar préstamo por id");
        Console.WriteLine("5. Consultar préstamos de una cuenta");
        Console.WriteLine("6. Listar todos los préstamos");
        Console.WriteLine("0. Salir");
    }

    private void EjecutaOpcion(int opcion)
    {
        switch (opcion)
        {
            case 1: Alta(); break;
            case 2: Baja(); break;
            case 3: Modificacion(); break;
            case 4: ConsultaPorId(); break;
            case 5: ConsultaPorCuenta(); break;
            case 6: MuestraLista(gestion.Todos); break;
            case 0: break;
            default: Console.WriteLine("Opción no válida."); break;
        }
    }

    // ---------- Operaciones ----------

    private void Alta()
    {
        Console.WriteLine("-- Alta de préstamo --");

        TipoPrestamo tipo = LeeTipo();
        string ccc = LeeCcc("CCC de la cuenta (20 dígitos): ");
        decimal importe = LeeImporte("Importe pedido (EUR): ");
        int maxCuotas = Prestamo.MaxCuotasDe(tipo);
        int numCuotas = LeeEnteroEntre($"Número de cuotas ({Prestamo.MinCuotas}-{maxCuotas}): ",
                                       Prestamo.MinCuotas, maxCuotas);
        DateTime fecha = LeeFecha("Fecha (dd/mm/aaaa, Enter = hoy): ", DateTime.Today);

        Prestamo prestamo = gestion.Alta(tipo, ccc, importe, numCuotas, fecha);

        Console.WriteLine("Préstamo dado de alta:");
        Console.WriteLine(prestamo);
    }

    private void Baja()
    {
        Console.WriteLine("-- Baja de préstamo --");

        Prestamo? prestamo = PidePrestamo();
        if (prestamo == null)
        {
            return;
        }

        Console.WriteLine(prestamo);
        if (LeeSiNo("¿Seguro que quieres darlo de baja? (s/n): "))
        {
            gestion.Baja(prestamo.Id);
            Console.WriteLine("Préstamo dado de baja.");
        }
    }

    private void Modificacion()
    {
        Console.WriteLine("-- Modificar préstamo --");

        Prestamo? prestamo = PidePrestamo();
        if (prestamo == null)
        {
            return;
        }

        Console.WriteLine(prestamo);
        Console.WriteLine("Pulsa Enter para dejar un dato como está (el tipo no se puede cambiar).");

        string ccc = LeeCcc($"CCC [{prestamo.Ccc}]: ", prestamo.Ccc);
        decimal importe = LeeImporte($"Importe pedido [{Prestamo.Euros(prestamo.ImportePedido)}]: ",
                                     prestamo.ImportePedido);
        int numCuotas = LeeEnteroEntre(
            $"Número de cuotas ({Prestamo.MinCuotas}-{prestamo.MaxCuotas}) [{prestamo.NumCuotas}]: ",
            Prestamo.MinCuotas, prestamo.MaxCuotas, prestamo.NumCuotas);
        DateTime fecha = LeeFecha(
            $"Fecha [{prestamo.Fecha.ToString(Prestamo.FormatoFecha, CultureInfo.InvariantCulture)}]: ",
            prestamo.Fecha);

        gestion.Modifica(prestamo.Id, ccc, importe, numCuotas, fecha);

        Console.WriteLine("Préstamo modificado:");
        Console.WriteLine(prestamo);
    }

    private void ConsultaPorId()
    {
        Prestamo? prestamo = PidePrestamo();
        if (prestamo != null)
        {
            Console.WriteLine(prestamo);
        }
    }

    private void ConsultaPorCuenta()
    {
        string ccc = LeeCcc("CCC de la cuenta: ");
        MuestraLista(gestion.BuscaPorCuenta(ccc));
    }

    private static void MuestraLista(IReadOnlyCollection<Prestamo> prestamos)
    {
        if (prestamos.Count == 0)
        {
            Console.WriteLine("No hay préstamos.");
            return;
        }

        foreach (Prestamo prestamo in prestamos)
        {
            Console.WriteLine(prestamo);
        }

        Console.WriteLine($"Total: {prestamos.Count} préstamo(s).");
    }

    /// <summary>Pide un id y devuelve el préstamo, o null (avisando) si no existe.</summary>
    private Prestamo? PidePrestamo()
    {
        int id = LeeEntero("Id del préstamo: ");
        Prestamo? prestamo = gestion.BuscaPorId(id);

        if (prestamo == null)
        {
            Console.WriteLine($"No existe ningún préstamo con id {id}.");
        }

        return prestamo;
    }

    // ---------- Lectura de datos por teclado ----------

    private static string LeeTexto(string mensaje)
    {
        Console.Write(mensaje);
        string? linea = Console.ReadLine();

        if (linea == null)
        {
            throw new EndOfStreamException();
        }

        return linea.Trim();
    }

    private static int LeeEntero(string mensaje)
    {
        while (true)
        {
            if (int.TryParse(LeeTexto(mensaje), out int valor))
            {
                return valor;
            }

            Console.WriteLine("  Escribe un número.");
        }
    }

    /// <summary>Lee un entero entre min y max. Si hay valor por defecto, Enter lo deja como está.</summary>
    private static int LeeEnteroEntre(string mensaje, int min, int max, int? porDefecto = null)
    {
        while (true)
        {
            string texto = LeeTexto(mensaje);

            if (texto == "" && porDefecto.HasValue)
            {
                return porDefecto.Value;
            }

            if (int.TryParse(texto, out int valor) && valor >= min && valor <= max)
            {
                return valor;
            }

            Console.WriteLine($"  Escribe un número entre {min} y {max}.");
        }
    }

    private static decimal LeeImporte(string mensaje, decimal? porDefecto = null)
    {
        while (true)
        {
            string texto = LeeTexto(mensaje);

            if (texto == "" && porDefecto.HasValue)
            {
                return porDefecto.Value;
            }

            if (PatronImporte.IsMatch(texto))
            {
                decimal importe = decimal.Parse(texto.Replace(',', '.'), CultureInfo.InvariantCulture);
                if (importe > 0)
                {
                    return importe;
                }
            }

            Console.WriteLine("  Importe no válido. Escribe solo cifras, por ejemplo 10000 o 10000,50.");
        }
    }

    private static string LeeCcc(string mensaje, string? porDefecto = null)
    {
        while (true)
        {
            // Se puede escribir con espacios o guiones: 1234 5678 90 1234567890
            string texto = LeeTexto(mensaje).Replace(" ", "").Replace("-", "");

            if (texto == "" && porDefecto != null)
            {
                return porDefecto;
            }

            if (Prestamo.EsCccValido(texto))
            {
                return texto;
            }

            Console.WriteLine($"  El CCC tiene que tener {Prestamo.LongitudCcc} dígitos.");
        }
    }

    private static DateTime LeeFecha(string mensaje, DateTime porDefecto)
    {
        while (true)
        {
            string texto = LeeTexto(mensaje);

            if (texto == "")
            {
                return porDefecto;
            }

            if (DateTime.TryParseExact(texto, "d/M/yyyy", CultureInfo.InvariantCulture,
                                       DateTimeStyles.None, out DateTime fecha))
            {
                return fecha;
            }

            Console.WriteLine("  Fecha no válida. Usa el formato dd/mm/aaaa.");
        }
    }

    private static TipoPrestamo LeeTipo()
    {
        int opcion = LeeEnteroEntre("Tipo (1 = consumo, 2 = vivienda): ", 1, 2);
        return opcion == 1 ? TipoPrestamo.Consumo : TipoPrestamo.Vivienda;
    }

    private static bool LeeSiNo(string mensaje)
    {
        while (true)
        {
            string texto = LeeTexto(mensaje).ToLowerInvariant();

            if (texto == "s" || texto == "si" || texto == "sí")
            {
                return true;
            }

            if (texto == "n" || texto == "no")
            {
                return false;
            }

            Console.WriteLine("  Responde s o n.");
        }
    }
}

// ===================================================================
// 4. SOLO PARA PROBAR ESTA PARTE POR SEPARADO
//    Main.cs está vacío, así que este Main hace que la parte de
//    préstamos arranque sola. Al unir el proyecto, borrad esta clase
//    y llamad desde el Main común a: MenuPrestamos.Ejecuta();
// ===================================================================

public static class PruebaPrestamos
{
    
}
