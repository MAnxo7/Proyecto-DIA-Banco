using System.Security.AccessControl;
using System.Xml.Linq;

public class GestionTransferencias
{   
    private Dictionary<int,Transferencia> transferencias_dict;
    private int actualID;

    public GestionTransferencias()
    {
        transferencias_dict = new Dictionary<int,Transferencia>();
        actualID = 0;
    }



    public Transferencia GetTransferencia(int id_transferencia)
    {
        Transferencia t = transferencias_dict[id_transferencia];
        return new Transferencia(t.Id_transferencia,t.CCC_Origen,t.CCC_Destino,t.Importe,t.Fecha,t.EsPeriodica);
    }

    public void CrearTransferencia(string CCC_Origen, 
                                string CCC_Destino, 
                                float importe, 
                                DateTime fecha,
                                bool tipo_periodica = false
    ){
        actualID++;
        Transferencia transferencia_actual = new(actualID,CCC_Origen,CCC_Destino,importe,fecha,tipo_periodica);
        transferencias_dict.Add(actualID,transferencia_actual);
    }

    public void EliminarTransferencia(int id){
        transferencias_dict.Remove(id);
    }

    public void ModificarTransferencia(int id, 
                                    string? CCC_Origen = null, 
                                    string? CCC_Destino = null, 
                                    float? Importe = null, 
                                    DateTime? Fecha = null,
                                    bool? tipo_periodica = null)
    {
        transferencias_dict[id].Modificar(CCC_Origen,CCC_Destino,Importe,Fecha,tipo_periodica);
    }

    public void GuardarEnXML(string ruta_fichero)
    {
        XElement root = new XElement("gestor_transferencas");
        XElement transferencias = new XElement("transferencias");
        foreach(Transferencia T in transferencias_dict.Values)
        {
            XElement transferencia = new("Transferencia");
            transferencia.Add(new XAttribute("ID",T.Id_transferencia));
            transferencia.Add(new XAttribute("CCC_Origen",T.Id_transferencia));
            transferencia.Add(new XAttribute("CCC_Destino",T.Id_transferencia));
            transferencia.Add(new XAttribute("Importe",T.Id_transferencia));
            transferencia.Add(new XAttribute("Fecha",T.Id_transferencia));
            transferencia.Add(new XAttribute("EsPeriodca",T.EsPeriodica));
            transferencias.Add(transferencia);
        }
        root.Add(new XElement("actualID",actualID));
        root.Add(transferencias);

        root.Save(ruta_fichero);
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
    
    public float Importe{get; private set;}
    
    public DateTime Fecha{get; private set;}


    public Transferencia(int id_transferencia, 
                        string CCC_Origen, 
                        string CCC_Destino, 
                        float importe, 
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
                        float? Importe = null, 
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
            this.Importe = (float)Importe;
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