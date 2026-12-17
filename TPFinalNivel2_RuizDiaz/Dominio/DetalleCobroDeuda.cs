using System;

namespace Dominio
{
    // Lo que se muestra al elegir un cobro de deuda en el historial: quién pagó, cuánto, con qué y cómo le quedó la cuenta.
    // "Antes" y "después" se calculan con lo que hay hoy en la base (si después se borró un fiado, ya no cuenta).
    public class DetalleCobroDeuda
    {
        public int IdCobro { get; set; }
        public DateTime Fecha { get; set; }
        public int IdCliente { get; set; }
        public string Cliente { get; set; }
        public decimal Monto { get; set; }
        public string MetodoPago { get; set; }

        // Deuda del cliente justo antes de este cobro (fiados hasta ese momento menos los cobros anteriores).
        public decimal DeudaAntes { get; set; }
        public decimal DeudaDespues { get { return DeudaAntes - Monto; } }

        // Si lo entregó en el momento de fiar una compra ("PAGA AHORA"): esa venta fiada.
        public int? IdVentaFiada { get; set; }
    }
}
