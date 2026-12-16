using System.Xml.Linq;

namespace Logica;
public class GestionTransferencias
{   
    public int CountTransferencias => transferencias_dict.Values.Count;
    private Dictionary<int,Transferencia> transferencias_dict;
    private int actualID;
    
    private readonly Func<string, bool> existeCuenta;

    public GestionTransferencias(Func<string, bool> existeCuenta)
    {
        this.existeCuenta = existeCuenta;
        transferencias_dict = new Dictionary<int,Transferencia>();
        actualID = 0;
    }

    // XML DEBE SER DELEGADO A BANCO Y ELIMINADO DE ESTA CLASE
    // YA QUE, no podemos crear existeCuenta se tiene que pasar si o si desde Banco y no creo que se pueda XMLizar. (Por eso la advertencia)
    private GestionTransferencias(int actual_id) 
    {
        existeCuenta = _ => true;
        transferencias_dict = new Dictionary<int,Transferencia>();
        actualID = actual_id;
    }


    public Transferencia GetTransferencia(int id_transferencia)
    {
        Transferencia t = transferencias_dict[id_transferencia];
        return new Transferencia(t.Id_transferencia,t.CCC_Origen,t.CCC_Destino,t.Importe,t.Fecha,t.EsPeriodica);
    }

    public List<Transferencia> GetAllTransferencias()
    {
        List<Transferencia> toRet = new();
        foreach(Transferencia t in transferencias_dict.Values)
        {
            toRet.Add(new(t.Id_transferencia,t.CCC_Origen,t.CCC_Destino,t.Importe,t.Fecha,t.EsPeriodica));
        }
        return toRet;
    }

    public void CrearTransferencia(string CCC_Origen, 
                                string CCC_Destino, 
                                decimal importe, 
                                DateTime fecha,
                                bool tipo_periodica = false,
                                bool destinoExterno = false
    ){
        if (!existeCuenta(CCC_Origen))
        {
            throw new ArgumentException(nameof(CCC_Origen),"La cuenta de origen no existe para una transferencia");
        }
        if (!destinoExterno && !existeCuenta(CCC_Destino))
        {
            throw new ArgumentException(nameof(CCC_Destino),"La cuenta de destino no existe para una transferencia");
        }
        if (importe <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(importe),"Importe negativo insertado para una transferencia");
        }
        actualID++;
        Transferencia transferencia_actual = new(actualID,CCC_Origen,CCC_Destino,importe,fecha,tipo_periodica);
        transferencias_dict.Add(actualID,transferencia_actual);
    }

    public void EliminarTransferencia(int id){
        if (!transferencias_dict.Remove(id))
        {
            throw new KeyNotFoundException();
        }
    }

    public void ModificarTransferencia(int id, 
                                    string? CCC_Origen = null, 
                                    string? CCC_Destino = null, 
                                    decimal? Importe = null, 
                                    DateTime? Fecha = null,
                                    bool? tipo_periodica = null,
                                    bool destinoExterno = false)
    {
        if (CCC_Origen is not null && !existeCuenta(CCC_Origen))
        {
            throw new ArgumentException(nameof(CCC_Origen),"La cuenta de origen no existe para una transferencia");
        }
        if (CCC_Destino is not null && !destinoExterno && !existeCuenta(CCC_Destino))
        {
            throw new ArgumentException(nameof(CCC_Destino),"La cuenta de destino no existe para una transferencia");
        }
        if (Importe is not null && Importe <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(Importe),"Importe negativo insertado para una transferencia");
        }
        transferencias_dict[id].Modificar(CCC_Origen,CCC_Destino,Importe,Fecha,tipo_periodica);
    }

    public void GuardarEnXML(string ruta_fichero)
    {
        XElement root = new XElement("gestor_transferencias");
        XElement transferencias = new XElement("transferencias");
        foreach(Transferencia T in transferencias_dict.Values)
        {
            XElement transferencia = new("Transferencia");
            transferencia.Add(new XAttribute("ID",T.Id_transferencia));
            transferencia.Add(new XAttribute("CCC_Origen",T.CCC_Origen));
            transferencia.Add(new XAttribute("CCC_Destino",T.CCC_Destino));
            transferencia.Add(new XAttribute("Importe",T.Importe));
            transferencia.Add(new XAttribute("Fecha",T.Fecha));
            transferencia.Add(new XAttribute("EsPeriodica",T.EsPeriodica));
            transferencias.Add(transferencia);
        }
        root.Add(new XElement("actualID",actualID));
        root.Add(transferencias);

        root.Save(ruta_fichero);
    }

    // Carga el XML en este mismo gestor para no perder el existeCuenta que pasa Banco
    public void Recuperar(string ruta_fichero)
    {
        GestionTransferencias cargado = CargarDeXML(ruta_fichero);
        transferencias_dict = cargado.transferencias_dict;
        actualID = cargado.actualID;
    }

    public static GestionTransferencias CargarDeXML(string ruta_fichero)
    {
        XElement root = XElement.Load(ruta_fichero);
        XElement transferencias = root.Element("transferencias")!;
        XElement actualID = root.Element("actualID")!;

        GestionTransferencias toRet = new(int.Parse(actualID.Value));

        foreach(XElement transferencia in transferencias.Descendants())
        {
            int id = (int)transferencia.Attribute("ID")!;
            string CCCOrigen = (string)transferencia.Attribute("CCC_Origen")!;
            string CCCDestino = (string)transferencia.Attribute("CCC_Destino")!;
            decimal importe = (decimal)transferencia.Attribute("Importe")!;
            DateTime fecha = (DateTime)transferencia.Attribute("Fecha")!;
            bool esPeriodica = (bool)transferencia.Attribute("EsPeriodica")!;

            toRet.transferencias_dict.Add(id,new Transferencia(id,CCCOrigen,CCCDestino,importe,fecha,esPeriodica));
        }

        return toRet;
    }

}

public class Transferencia {
    private enum TipoT
    {
        Puntual,
        Periodica
    }
    public int Id_transferencia {get;}

    private TipoT _tipo;

    public bool EsPeriodica {get{return _tipo == TipoT.Periodica;}}
    
    public string CCC_Origen{get; private set;}
    
    public string CCC_Destino{get; private set;}
    
    public decimal Importe{get; private set;}
    
    public DateTime Fecha{get; private set;}


    public Transferencia(int id_transferencia, 
                        string CCC_Origen, 
                        string CCC_Destino, 
                        decimal importe, 
                        DateTime fecha,
                        bool tipo_periodica = false
    ){
        this.Id_transferencia = id_transferencia;
        this.CCC_Origen = CCC_Origen;
        this.CCC_Destino = CCC_Destino;
        this.Importe = importe;
        this.Fecha = fecha;
        this._tipo = tipo_periodica? TipoT.Periodica : TipoT.Puntual;
    }

    public void Modificar(string? CCC_Origen = null, 
                        string? CCC_Destino = null, 
                        decimal? Importe = null, 
                        DateTime? Fecha = null,
                        bool? tipo_periodica = null
    )
    {
        if (CCC_Origen != null)
        {
            this.CCC_Origen = CCC_Origen;
        }
        if (CCC_Destino != null)
        {
            this.CCC_Destino = CCC_Destino;
        }
        if (Importe != null)
        {
            this.Importe = (decimal)Importe;
        }
        if (Fecha != null)
        {
            this.Fecha = (DateTime)Fecha;
        }
        if (tipo_periodica != null)
        {
            this._tipo = (bool)tipo_periodica? TipoT.Periodica : TipoT.Puntual;
        }
   }  


}