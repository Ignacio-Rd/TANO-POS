using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Dominio
{
    public class DetalleCompra
    {

        public string IdProducto { get; set; }
        public string NombreProducto { get; set; } // Útil para mostrar en la grilla
        public int Cantidad
        {
            get; set;
        }
        [DisplayName("PrecioVenta")]
        public decimal PrecioVenta { get; set; }
        public decimal PrecioCosto { get; set; }
        public decimal Monto { get; set; }

        // true cuando el ítem trae precios nuevos de costo y de venta para aplicar al artículo.
        // Al finalizar el ingreso se guardan junto con el stock (una sola vez); si es false solo se suma stock.
        public bool ActualizaPrecios { get; set; }
    }
}
