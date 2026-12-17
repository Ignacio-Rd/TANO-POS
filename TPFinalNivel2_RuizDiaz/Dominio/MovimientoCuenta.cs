using System;
using System.ComponentModel;

namespace Dominio
{
    // Una fila del historial de un deudor: una compra fiada o un pago.
    // En una compra fiada se ve cuánto costó, cuánto pagó en el momento (pago parcial) y cuánto quedó fiado de verdad;
    // lo entregado al fiar ya está en esa misma fila, no aparece como un pago aparte.
    public class MovimientoCuenta
    {
        public const string TipoFio = "FIÓ";
        public const string TipoFioConPagoParcial = "FIÓ (pago parcial)";
        public const string TipoPago = "PAGÓ";

        public DateTime Fecha { get; set; }

        [DisplayName("Movimiento")]
        public string Tipo { get; set; }

        // Solo en compras fiadas: el total de la compra.
        [DisplayName("Compra")]
        public decimal? Compra { get; set; }

        // En una compra fiada: lo que entregó en el momento (null si no entregó nada). En un pago: lo que pagó.
        [DisplayName("Pagó")]
        public decimal? Pago { get; set; }

        // Solo en compras fiadas: lo que realmente quedó debiendo de esa compra (total - lo que pagó en el momento).
        [DisplayName("Fió")]
        public decimal? Fio { get; set; }

        // Lo que debía el cliente después de este movimiento.
        [DisplayName("Saldo pendiente")]
        public decimal Saldo { get; set; }

        // La venta fiada (0 en un pago).
        public int IdVenta { get; set; }

        public bool EsFiado { get { return IdVenta > 0; } }

        // Cuánto cambió la deuda con este movimiento: sube lo fiado, baja lo pagado.
        public decimal CambioDeuda { get { return EsFiado ? (Fio ?? 0m) : -(Pago ?? 0m); } }
    }
}
