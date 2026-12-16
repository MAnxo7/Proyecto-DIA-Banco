using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Logica;

// El DNI es la clave del cliente, por eso no se puede cambiar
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

    // --- Validaciones (static para poder usarlas también desde la pantalla) ---

    // DNI (8 números y letra) o NIE (X, Y o Z, 7 números y letra).
    // Comprueba también que la letra sea la correcta.
    public static bool DniValido(string dni)
    {
        if (string.IsNullOrWhiteSpace(dni)) return false;
        dni = dni.Trim().ToUpperInvariant();

        if (!Regex.IsMatch(dni, @"^[XYZ0-9]\d{7}[A-Z]$")) return false;

        // En el NIE la X vale 0, la Y 1 y la Z 2
        string numero = dni[0] switch
        {
            'X' => "0" + dni[1..8],
            'Y' => "1" + dni[1..8],
            'Z' => "2" + dni[1..8],
            _ => dni[..8]
        };

        return LetrasDni[int.Parse(numero) % 23] == dni[8];
    }

    // 9 números que empiezan por 6, 7, 8 o 9. Se puede poner +34 delante
    public static bool TelefonoValido(string tlf) =>
        !string.IsNullOrWhiteSpace(tlf) && Regex.IsMatch(tlf.Replace(" ", ""), @"^(\+34)?[6789]\d{8}$");

    public static bool EmailValido(string email) =>
        !string.IsNullOrWhiteSpace(email) && Regex.IsMatch(email.Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]+$");

    public override string ToString() => $"{Dni} - {Nombre}";

    public override bool Equals(object? obj) => obj is Cliente c && c.Dni == Dni;

    public override int GetHashCode() => Dni.GetHashCode();
}

// Gestión de clientes: altas, bajas, modificaciones, consultas y XML
public class GestionClientes
{
    public const string ArchivoPorDefecto = "clientes.xml";

    // Nos lo pasa Banco para saber si un cliente tiene cuentas
    private readonly Func<string, bool> tieneCuentas;

    public GestionClientes(Func<string, bool>? tieneCuentas = null)
    {
        this.tieneCuentas = tieneCuentas ?? (_ => false);
    }

    public ObservableCollection<Cliente> Clientes { get; } = new();

    public int Count => Clientes.Count;

    // --- Altas ---

    public void Alta(Cliente cliente)
    {
        ArgumentNullException.ThrowIfNull(cliente);
        if (Existe(cliente.Dni))
            throw new InvalidOperationException($"Ya existe un cliente con DNI {cliente.Dni}");
        Clientes.Add(cliente);
    }

    // --- Bajas ---

    // Devuelve false si no existía. Si el cliente tiene cuentas lanza una excepción
    public bool Baja(string dni)
    {
        var cliente = Buscar(dni);
        if (cliente == null) return false;

        if (tieneCuentas(cliente.Dni))
            throw new InvalidOperationException(
                $"No se puede dar de baja: {cliente.Dni} es titular de alguna cuenta. Ciérralas o quítalo como titular primero.");

        return Clientes.Remove(cliente);
    }

    // --- Modificaciones ---

    // Todo menos el DNI
    public void Modificar(string dni, string nombre, string telefono, string email, string direccion)
    {
        var cliente = Buscar(dni)
            ?? throw new KeyNotFoundException($"No existe ningún cliente con DNI {dni}");

        // Creamos un cliente nuevo solo para validar los datos,
        // así si algo está mal no se queda a medias
        var validado = new Cliente(cliente.Dni, nombre, telefono, email, direccion);

        cliente.Nombre = validado.Nombre;
        cliente.Telefono = validado.Telefono;
        cliente.Email = validado.Email;
        cliente.Direccion = validado.Direccion;

        // Lo volvemos a poner en la lista para que se refresque
        int i = Clientes.IndexOf(cliente);
        Clientes[i] = cliente;
    }

    // --- Consultas ---

    public bool Existe(string dni) => Buscar(dni) != null;

    public Cliente? Buscar(string dni)
    {
        if (string.IsNullOrWhiteSpace(dni)) return null;
        dni = dni.Trim().ToUpperInvariant();
        return Clientes.FirstOrDefault(c => c.Dni == dni);
    }

    // Busca el texto en el DNI, nombre, teléfono o email, sin mirar mayúsculas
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

    // --- Guardar (XML) ---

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

    // --- Cargar (XML) ---

    // Sustituye los clientes actuales. Si el archivo no existe no hace nada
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