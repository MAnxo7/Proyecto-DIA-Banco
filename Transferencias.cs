using System.Security.AccessControl;

public class GestionTransferencias
{   
    private Dictionary<int,Transferencia> transferencias_dict;
    private int actualID;

    public GestionTransferencias()
    {
        transferencias_dict = new Dictionary<int,Transferencia>();
        actualID = 0;
    }

    public void CrearTransferencia(String CCC_Origen, 
    String CCC_Destino, 
    float importe, 
    DateTime fecha,
    bool tipo_periodica = false
    ){
        actualID++;
        Transferencia transferencia_actual = new Transferencia(actualID,CCC_Origen,CCC_Destino,importe,fecha,tipo_periodica);
        transferencias_dict.Add(actualID,transferencia_actual);
    }

}

public class Transferencia {
    private enum TipoT
    {
        Puntual,
        Periodica
    }
    private int id_transferencia;
    private TipoT tipo;
    private String CCC_Origen;
    private String CCC_Destino;
    private float importe;
    private DateTime fecha;

    public Transferencia(int id_transferencia, 
    String CCC_Origen, 
    String CCC_Destino, 
    float importe, 
    DateTime fecha,
    bool tipo_periodica = false
    ){
        this.id_transferencia = id_transferencia;
        this.CCC_Origen = CCC_Origen;
        this.CCC_Destino = CCC_Destino;
        this.importe = importe;
        this.fecha = fecha;
        this.tipo = tipo_periodica? TipoT.Periodica : TipoT.Puntual;
    }


}