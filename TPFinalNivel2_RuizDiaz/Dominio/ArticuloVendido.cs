using System.ComponentModel;

namespace Dominio
{
    // Una fila del "Informe de artículos": un artículo con todas las unidades que se vendieron de él en el período
    // (sumadas, una sola fila por artículo) y el stock que le queda hoy.
    public class ArticuloVendido
    {
        [DisplayName("Código")]
        public string Codigo { get; set; }

        public string Nombre { get; set; }

        [DisplayName("Descripción")]
        public string Descripcion { get; set; }

        [DisplayName("Cantidad vendida")]
        public int CantidadVendida { get; set; }

        [DisplayName("Stock actual")]
        public int StockActual { get; set; }
    }
}
