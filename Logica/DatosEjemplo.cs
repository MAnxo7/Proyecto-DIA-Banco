using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using GestionBancaria;

namespace Logica;

/// <summary>
/// Datos de ejemplo para tener siempre el banco con contenido.
/// Se generan con una semilla fija (siempre salen los mismos) y usando los métodos
/// normales de cada módulo, así que pasan todas las validaciones (DNI con letra
/// correcta, teléfonos, emails, CCC de 20 dígitos, cuotas, saldos…).
///
/// Es idempotente: al arrancar solo añade los clientes de ejemplo que falten,
/// y solo crea cuentas, préstamos y transferencias para esos clientes nuevos.
/// </summary>
public static class DatosEjemplo
{
    private const string LetrasDni = "TRWAGMYFPDXBNJZSQVHLCKE";

    private static readonly string[] Nombres =
    {
        "Lucía", "Hugo", "Martina", "Mateo", "Sofía", "Leo", "Julia", "Daniel",
        "Paula", "Alejandro", "Valeria", "Pablo", "Carmen", "Manuel", "Elena", "Álvaro"
    };

    private static readonly string[] Apellidos =
    {
        "García", "Fernández", "González", "Rodríguez", "López", "Martínez", "Sánchez",
        "Pérez", "Gómez", "Martín", "Jiménez", "Ruiz", "Hernández", "Díaz", "Moreno",
        "Álvarez", "Romero", "Otero", "Castro", "Iglesias"
    };

    private static readonly string[] Calles =
    {
        "Rúa do Príncipe", "Avenida de García Barbón", "Calle Mayor", "Rúa Urzaiz",
        "Avenida de Castelao", "Calle Gran Vía", "Rúa Real", "Paseo de Alfonso XII",
        "Calle Ronda de Don Bosco", "Avenida de Madrid"
    };

    private static readonly string[] Ciudades =
    {
        "Ourense", "Vigo", "Pontevedra", "Santiago de Compostela", "A Coruña", "Lugo", "Madrid"
    };

    /// <summary>Añade los datos de ejemplo que falten. Devuelve cuántos clientes ha añadido.</summary>
    public static int Asegurar(Banco banco, int numClientes = 12)
    {
        var rnd = new Random(2026);   // semilla fija → siempre los mismos datos
        var nuevos = new List<Cliente>();

        // ------------------------------ Clientes ------------------------------
        for (int i = 0; i < numClientes; i++)
        {
            string nombre = Nombres[rnd.Next(Nombres.Length)];
            string ape1 = Apellidos[rnd.Next(Apellidos.Length)];
            string ape2 = Apellidos[rnd.Next(Apellidos.Length)];
            string dni = GenerarDni(rnd);
            string telefono = (rnd.Next(2) == 0 ? "6" : "7") + rnd.Next(10_000_000, 99_999_999);
            string email = $"{SinTildes(nombre)}.{SinTildes(ape1)}{rnd.Next(10, 99)}@gmail.com".ToLowerInvariant();
            string direccion = $"{Calles[rnd.Next(Calles.Length)]}, {rnd.Next(1, 120)}, {Ciudades[rnd.Next(Ciudades.Length)]}";

            if (banco.gestionBancaria.Existe(dni)) continue;

            try
            {
                var cliente = new Cliente(dni, $"{nombre} {ape1} {ape2}", telefono, email, direccion);
                banco.gestionBancaria.Alta(cliente);
                nuevos.Add(cliente);
            }
            catch (Exception) { /* si alguno no valida, se salta */ }
        }

        if (nuevos.Count == 0) return 0;

        // ------------------------------ Cuentas ------------------------------
        var cuentasNuevas = new List<Cuenta>();
        foreach (var cliente in nuevos)
        {
            int numCuentas = rnd.Next(1, 4);   // 1 a 3 cuentas por cliente
            for (int k = 0; k < numCuentas; k++)
            {
                var titulares = new List<string> { cliente.Dni };

                // Algunas cuentas compartidas con otro cliente nuevo
                if (k > 0 && rnd.Next(4) == 0)
                {
                    var otro = nuevos[rnd.Next(nuevos.Count)];
                    if (otro.Dni != cliente.Dni) titulares.Add(otro.Dni);
                }

                string ccc = GenerarCcc(rnd, banco);
                DateTime apertura = DateTime.Today.AddDays(-rnd.Next(60, 1500));

                try
                {
                    Cuenta cuenta = k == 0
                        ? (Cuenta)new CuentaCorriente(ccc, titulares, apertura)   // la primera siempre corriente
                        : rnd.Next(2) == 0
                            ? (Cuenta)new CuentaAhorro(ccc, titulares, Math.Round(0.5m + (decimal)rnd.NextDouble() * 1.5m, 2), apertura)
                            : (Cuenta)new CuentaVivienda(ccc, titulares, Math.Round(1m + (decimal)rnd.NextDouble() * 2m, 2), apertura);

                    banco.gestionCuentas.CrearCuenta(cuenta);
                    banco.gestionCuentas.Depositar(ccc, rnd.Next(5, 400) * 50m);   // 250 € a 20.000 €
                    cuentasNuevas.Add(cuenta);
                }
                catch (Exception) { }
            }
        }

        // ------------------------------ Préstamos ------------------------------
        foreach (var cuenta in cuentasNuevas.Where(_ => rnd.Next(3) == 0))
        {
            var tipo = rnd.Next(3) == 0 ? TipoPrestamo.Vivienda : TipoPrestamo.Consumo;
            decimal importe = tipo == TipoPrestamo.Vivienda
                ? rnd.Next(60, 300) * 1000m      // 60.000 € a 300.000 €
                : rnd.Next(10, 300) * 100m;      // 1.000 € a 30.000 €
            int maxAnios = Prestamo.MaxCuotasDe(tipo) / 12;
            int cuotas = rnd.Next(1, maxAnios + 1) * 12;
            DateTime fecha = DateTime.Today.AddDays(-rnd.Next(0, 365));

            try { banco.ConcederPrestamo(tipo, cuenta.CCC, importe, cuotas, fecha); }
            catch (Exception) { }
        }

        // ---------------------------- Transferencias ----------------------------
        // Solo las cuentas corrientes permiten retiradas, así que son el origen
        var corrientes = cuentasNuevas.OfType<CuentaCorriente>().ToList();
        var todas = banco.gestionCuentas.ObtenerTodas();
        for (int i = 0; i < nuevos.Count * 2 && corrientes.Count > 0 && todas.Count > 1; i++)
        {
            var origen = corrientes[rnd.Next(corrientes.Count)];
            decimal saldo = banco.gestionCuentas.ConsultarSaldo(origen.CCC);
            if (saldo < 20) continue;

            decimal importe = Math.Round(saldo * (decimal)(0.02 + rnd.NextDouble() * 0.15), 2);
            DateTime fecha = DateTime.Today.AddDays(-rnd.Next(0, 180));
            bool periodica = rnd.Next(5) == 0;
            bool externa = rnd.Next(6) == 0;

            string destino;
            if (externa)
            {
                destino = GenerarCcc(rnd, banco);   // CCC que no es de este banco
            }
            else
            {
                destino = todas[rnd.Next(todas.Count)].CCC;
                if (destino == origen.CCC) continue;
            }

            try { banco.RealizarTransferencia(origen.CCC, destino, importe, fecha, periodica, externa); }
            catch (Exception) { }
        }

        return nuevos.Count;
    }

    // DNI válido: 8 dígitos + letra de control
    private static string GenerarDni(Random rnd)
    {
        int numero = rnd.Next(10_000_000, 99_999_999);
        return numero.ToString("D8") + LetrasDni[numero % 23];
    }

    // CCC de 20 dígitos que no exista ya
    private static string GenerarCcc(Random rnd, Banco banco)
    {
        string[] entidades = { "2100", "0049", "0182", "2080", "0081" };
        string ccc;
        do
        {
            var sb = new StringBuilder(entidades[rnd.Next(entidades.Length)]);
            while (sb.Length < 20) sb.Append(rnd.Next(10));
            ccc = sb.ToString();
        } while (banco.gestionCuentas.ExisteCuenta(ccc));
        return ccc;
    }

    private static string SinTildes(string texto)
    {
        var sb = new StringBuilder();
        foreach (char c in texto.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        return sb.ToString();
    }
}
