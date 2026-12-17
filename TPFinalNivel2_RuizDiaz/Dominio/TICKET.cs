using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Dominio
{
    public class TICKET
    {
        public int IdVenta { get; set; }

        public DateTime fechaVenta { get; set; }

        public List<Venta_Por_Producto> venta_Por_Productos { get; set; }

        public decimal total { get; set; }

        public string impuestos { get; set; }

        public decimal TotalFinal { get; set; }

        // Cómo se pagó, parte por parte (una por medio de pago). En un pago con un solo medio el ticket sale como siempre;
        // con más de uno lista cada parte con su propio recargo.
        public List<PagoVenta> Pagos { get; set; } = new List<PagoVenta>();

        public bool EsPagoMixto { get { return Pagos != null && Pagos.Count > 1; } }
    }
}
