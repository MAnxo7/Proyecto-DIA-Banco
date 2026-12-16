// GestionPrestamos.cs - Parte de préstamos (David Mariño Rey).
//
// Todo en un solo archivo:
//   1. Modelo: Prestamo (abstracta), PrestamoConsumo y PrestamoVivienda.
//   2. GestionPrestamos: altas, bajas, modificaciones, consultas y guardado en XML.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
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
    /// <param name="existeCuenta">Dice si existe una cuenta con ese CCC (lo pasa Banco).</param>
    public GestionPrestamos(Func<string, bool> existeCuenta)
    {
        this.existeCuenta = existeCuenta;
    }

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
