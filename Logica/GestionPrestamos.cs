// Parte de préstamos (David Mariño Rey).
// Arriba están las clases de los préstamos y abajo GestionPrestamos.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;

namespace GestionBancaria;

// --- Préstamos ---
// Cada préstamo va asociado a una cuenta. Consumo: 8% de costes y de 12 a 120 cuotas.
// Vivienda: 5% de costes y hasta 360 cuotas (30 años).

public enum TipoPrestamo
{
    Consumo,
    Vivienda
}

// Solo guardamos el importe pedido y las cuotas. El total y la cuota se
// calculan cada vez, así nunca se quedan desactualizados.
public abstract class Prestamo
{
    public const int MinCuotas = 12;
    public const int LongitudCcc = 20;

    protected Prestamo(int id, string ccc, decimal importePedido, int numCuotas, DateTime fecha)
    {
        Id = id;

        // Modifica ya lo valida todo. MaxCuotas funciona aunque estemos en el
        // constructor del padre, porque C# ya usa la versión de la clase hija.
        Modifica(ccc, importePedido, numCuotas, fecha);
    }

    public int Id { get; }
    public string Ccc { get; private set; }
    public decimal ImportePedido { get; private set; }
    public int NumCuotas { get; private set; }
    public DateTime Fecha { get; private set; }

    // Esto cambia según el tipo, cada clase hija pone sus valores
    public abstract TipoPrestamo Tipo { get; }
    public abstract decimal PorcentajeCostes { get; }   // 0.08 es un 8%
    public abstract int MaxCuotas { get; }

    // "consumo" o "vivienda", para los mensajes de error
    public string NombreTipo => Tipo.ToString().ToLowerInvariant();

    // Lo pedido más los costes, por ejemplo 10000 al consumo son 10800
    public decimal ImporteTotal => RedondeaCentimos(ImportePedido * (1 + PorcentajeCostes));

    public decimal Cuota => RedondeaCentimos(ImporteTotal / NumCuotas);

    // El id y el tipo no se pueden cambiar. Primero se valida todo y si algo
    // está mal se lanza la excepción sin haber cambiado nada.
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

    // 20 dígitos exactos
    public static bool EsCccValido(string ccc)
    {
        return ccc != null
            && ccc.Length == LongitudCcc
            && ccc.All(c => c >= '0' && c <= '9');
    }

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

    // Para saber el máximo de cuotas antes de crear el préstamo (lo usa la pantalla)
    public static int MaxCuotasDe(TipoPrestamo tipo)
    {
        return tipo switch
        {
            TipoPrestamo.Consumo => PrestamoConsumo.MaximoCuotas,
            TipoPrestamo.Vivienda => PrestamoVivienda.MaximoCuotas,
            _ => throw new ArgumentException($"Tipo de préstamo desconocido: {tipo}")
        };
    }

    // Redondeo a céntimos como se hace a mano (0,525 da 0,53).
    // Math.Round sin más daría 0,52.
    private static decimal RedondeaCentimos(decimal importe)
    {
        return Math.Round(importe, 2, MidpointRounding.AwayFromZero);
    }
}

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

// --- Gestión de préstamos: altas, bajas, modificaciones, consultas y XML ---

public class GestionPrestamos
{
    // Fecha en formato año-mes-día para que no dependa del idioma del ordenador
    private const string FormatoFechaXml = "yyyy-MM-dd";

    private readonly List<Prestamo> prestamos = new List<Prestamo>();
    private readonly Func<string, bool> existeCuenta;
    private int siguienteId = 1;

    // existeCuenta nos lo pasa Banco para comprobar que la cuenta existe
    public GestionPrestamos(Func<string, bool> existeCuenta)
    {
        this.existeCuenta = existeCuenta;
    }

    // --- Altas, bajas y modificaciones ---

    public Prestamo Alta(TipoPrestamo tipo, string ccc, decimal importePedido, int numCuotas, DateTime fecha)
    {
        CompruebaCuenta(ccc);

        Prestamo prestamo = Prestamo.Crea(tipo, siguienteId, ccc, importePedido, numCuotas, fecha);
        prestamos.Add(prestamo);
        siguienteId++;

        return prestamo;
    }

    // Devuelve false si no existía
    public bool Baja(int id)
    {
        return prestamos.RemoveAll(p => p.Id == id) > 0;
    }

    public void Modifica(int id, string ccc, decimal importePedido, int numCuotas, DateTime fecha)
    {
        Prestamo prestamo = BuscaPorId(id)
            ?? throw new ArgumentException($"No existe ningún préstamo con id {id}.");

        CompruebaCuenta(ccc);
        prestamo.Modifica(ccc, importePedido, numCuotas, fecha);
    }

    // --- Consultas ---

    // null si no existe
    public Prestamo? BuscaPorId(int id)
    {
        return prestamos.FirstOrDefault(p => p.Id == id);
    }

    // Ordenados del más antiguo al más nuevo
    public List<Prestamo> BuscaPorCuenta(string ccc)
    {
        return (from p in prestamos
                where p.Ccc == ccc
                orderby p.Fecha
                select p).ToList();
    }

    // --- Guardar y cargar ---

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

    // Sustituye los préstamos que hubiera. Si el archivo tiene algún error no cambia nada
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

        // Guardamos el siguiente id para no repetir el de un préstamo que se borró
        int mayorId = prestamos.Count == 0 ? 0 : prestamos.Max(p => p.Id);
        siguienteId = Math.Max((int?) raiz.Attribute("siguienteId") ?? 1, mayorId + 1);
    }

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
