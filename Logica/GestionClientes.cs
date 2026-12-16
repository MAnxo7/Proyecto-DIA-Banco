using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Logica;

/// <summary>
/// Cliente del banco. El DNI es la clave y no se puede modificar una vez creado.
/// </summary>
public class Cliente
{
    private const string LetrasDni = "TRWAGMYFPDXBNJZSQVHLCKE";

    private string _nombre = "";
    private string _telefono = "";
    private string _email = "";
    private string _direccion = "";

    public Cliente(string dni, string nombre, string telefono, string email, string direccion)
    {
        dni = (dni ?? "").Trim().ToUpperInvariant();
        if (!DniValido(dni))
            throw new ArgumentException($"DNI no válido: '{dni}'");

        Dni = dni;
        Nombre = nombre;
        Telefono = telefono;
        Email = email;
        Direccion = direccion;
    }

    public string Dni { get; }

    public string Nombre
    {
        get => _nombre;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("El nombre no puede estar vacío");
            _nombre = value.Trim();
        }
    }

    public string Telefono
    {
        get => _telefono;
        set
        {
            var tlf = (value ?? "").Replace(" ", "").Trim();
            if (!TelefonoValido(tlf))
                throw new ArgumentException($"Teléfono no válido: '{value}'");
            _telefono = tlf;
        }
    }

    public string Email
    {
        get => _email;
        set
        {
            var email = (value ?? "").Trim();
            if (!EmailValido(email))
                throw new ArgumentException($"Email no válido: '{value}'");
            _email = email;
        }
    }

    public string Direccion
    {
        get => _direccion;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("La dirección postal no puede estar vacía");
            _direccion = value.Trim();
        }
    }

    // ---------- Validaciones (estáticas para poder usarlas desde la UI) ----------

    /// <summary>DNI (8 dígitos + letra) o NIE (X/Y/Z + 7 dígitos + letra), con letra de control.</summary>
    public static bool DniValido(string dni)
    {
        if (string.IsNullOrWhiteSpace(dni)) return false;
        dni = dni.Trim().ToUpperInvariant();

        if (!Regex.IsMatch(dni, @"^[XYZ0-9]\d{7}[A-Z]$")) return false;

        // NIE: X->0, Y->1, Z->2
        string numero = dni[0] switch
        {
            'X' => "0" + dni[1..8],
            'Y' => "1" + dni[1..8],
            'Z' => "2" + dni[1..8],
            _ => dni[..8]
        };

        return LetrasDni[int.Parse(numero) % 23] == dni[8];
    }

    /// <summary>Teléfono español: 9 dígitos empezando por 6, 7, 8 o 9 (opcionalmente con +34).</summary>
    public static bool TelefonoValido(string tlf) =>
        !string.IsNullOrWhiteSpace(tlf) && Regex.IsMatch(tlf.Replace(" ", ""), @"^(\+34)?[6789]\d{8}$");

    public static bool EmailValido(string email) =>
        !string.IsNullOrWhiteSpace(email) && Regex.IsMatch(email.Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]+$");

    public override string ToString() => $"{Dni} - {Nombre}";

    public override bool Equals(object? obj) => obj is Cliente c && c.Dni == Dni;

    public override int GetHashCode() => Dni.GetHashCode();
}

/// <summary>
/// Gestión de clientes: altas, bajas, modificaciones, consultas, y salvaguarda/recuperación en XML.
/// La colección es observable para poder enlazarla directamente desde Avalonia.
/// </summary>
public class GestionClientes
{
    public const string ArchivoPorDefecto = "clientes.xml";

    // Dice si un DNI es titular de alguna cuenta (lo pasa Banco)
    private readonly Func<string, bool> tieneCuentas;

    public GestionClientes(Func<string, bool>? tieneCuentas = null)
    {
        this.tieneCuentas = tieneCuentas ?? (_ => false);
    }

    public ObservableCollection<Cliente> Clientes { get; } = new();

    public int Count => Clientes.Count;

    // ---------------------------- Altas ----------------------------

    public void Alta(Cliente cliente)
    {
        ArgumentNullException.ThrowIfNull(cliente);
        if (Existe(cliente.Dni))
            throw new InvalidOperationException($"Ya existe un cliente con DNI {cliente.Dni}");
        Clientes.Add(cliente);
    }

    // ---------------------------- Bajas ----------------------------

    /// <returns>true si se eliminó, false si no existía.</returns>
    /// <exception cref="InvalidOperationException">Si el cliente es titular de alguna cuenta.</exception>
    public bool Baja(string dni)
    {
        var cliente = Buscar(dni);
        if (cliente == null) return false;

        if (tieneCuentas(cliente.Dni))
            throw new InvalidOperationException(
                $"No se puede dar de baja: {cliente.Dni} es titular de alguna cuenta. Ciérralas o quítalo como titular primero.");

        return Clientes.Remove(cliente);
    }

    // ------------------------ Modificaciones ------------------------

    /// <summary>Modifica los datos de un cliente (el DNI no se puede cambiar).</summary>
    public void Modificar(string dni, string nombre, string telefono, string email, string direccion)
    {
        var cliente = Buscar(dni)
            ?? throw new KeyNotFoundException($"No existe ningún cliente con DNI {dni}");

        // Validamos todo antes de tocar nada, para no dejar el cliente a medias
        var validado = new Cliente(cliente.Dni, nombre, telefono, email, direccion);

        cliente.Nombre = validado.Nombre;
        cliente.Telefono = validado.Telefono;
        cliente.Email = validado.Email;
        cliente.Direccion = validado.Direccion;

        // Reemplazamos el elemento para que la UI refresque la lista
        int i = Clientes.IndexOf(cliente);
        Clientes[i] = cliente;
    }

    // -------------------------- Consultas --------------------------

    public bool Existe(string dni) => Buscar(dni) != null;

    public Cliente? Buscar(string dni)
    {
        if (string.IsNullOrWhiteSpace(dni)) return null;
        dni = dni.Trim().ToUpperInvariant();
        return Clientes.FirstOrDefault(c => c.Dni == dni);
    }

    /// <summary>Búsqueda libre por DNI, nombre, teléfono o email (contiene, sin distinguir mayúsculas).</summary>
    public IEnumerable<Cliente> Filtrar(string texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return Clientes;
        texto = texto.Trim();
        return Clientes.Where(c =>
            c.Dni.Contains(texto, StringComparison.OrdinalIgnoreCase) ||
            c.Nombre.Contains(texto, StringComparison.OrdinalIgnoreCase) ||
            c.Telefono.Contains(texto, StringComparison.OrdinalIgnoreCase) ||
            c.Email.Contains(texto, StringComparison.OrdinalIgnoreCase));
    }

    // -------------------- Salvaguarda (XML) --------------------

    public void Guardar(string ruta = ArchivoPorDefecto)
    {
        var doc = new XDocument(
            new XDeclaration("1.0", "utf-8", "yes"),
            new XElement("clientes",
                Clientes.Select(c =>
                    new XElement("cliente",
                        new XAttribute("dni", c.Dni),
                        new XElement("nombre", c.Nombre),
                        new XElement("telefono", c.Telefono),
                        new XElement("email", c.Email),
                        new XElement("direccion", c.Direccion)))));

        doc.Save(ruta);
    }

    // -------------------- Recuperación (XML) --------------------

    /// <summary>Carga los clientes del XML, sustituyendo los actuales. Si el archivo no existe no hace nada.</summary>
    public void Cargar(string ruta = ArchivoPorDefecto)
    {
        if (!File.Exists(ruta)) return;

        var doc = XDocument.Load(ruta);
        var root = doc.Root;
        if (root == null || root.Name != "clientes")
            throw new FormatException("El XML no tiene el formato esperado (<clientes>)");

        var cargados = root.Elements("cliente")
            .Select(e => new Cliente(
                (string?)e.Attribute("dni") ?? "",
                (string?)e.Element("nombre") ?? "",
                (string?)e.Element("telefono") ?? "",
                (string?)e.Element("email") ?? "",
                (string?)e.Element("direccion") ?? ""))
            .ToList();

        var duplicado = cargados.GroupBy(c => c.Dni).FirstOrDefault(g => g.Count() > 1);
        if (duplicado != null)
            throw new FormatException($"DNI duplicado en el XML: {duplicado.Key}");

        Clientes.Clear();
        foreach (var c in cargados)
            Clientes.Add(c);
    }
}