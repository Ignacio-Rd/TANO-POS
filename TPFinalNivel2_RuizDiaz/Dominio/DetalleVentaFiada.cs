using System;

namespace Dominio
{
    // Lo que se muestra al elegir una venta fiada en el historial: si fió toda la compra o si pagó una parte en el momento,
    // y cómo le quedó la cuenta. Hay dos formas de pago parcial:
    //  - "PAGA AHORA" de Fiar venta: se fía toda la compra y lo entregado queda como cobro de deuda (mismo cliente y hora).
    //  - Fiado parcial anterior (fiar solo algunas unidades): lo pagado quedó como otra venta, sin cliente, a la misma hora.
    // "Antes" y "después" se calculan con lo que hay hoy en la base (si después se borró un fiado, ya no cuenta).
    public class DetalleVentaFiada
    {
        public int IdVenta { get; set; }
        public DateTime Fecha { get; set; }
        public int IdCliente { get; set; }
        public string Cliente { get; set; }

        // Lo que se sumó a la deuda con esta venta (su total, con recargo si lo hubo).
        public decimal Total { get; set; }

        // "PAGA AHORA": el cobro registrado junto con el fiado (null si no entregó nada).
        public int? IdCobro { get; set; }
        public decimal PagoEnElMomento { get; set; }
        public string MetodoPagoEnElMomento { get; set; }

        // Fiado parcial anterior: la venta con los productos que no se fiaron y se pagaron en el momento.
        public int? IdVentaPagadaAparte { get; set; }
        public decimal TotalPagadoAparte { get; set; }
        public string MetodoPagadoAparte { get; set; }

        // Deuda del cliente justo antes de esta venta (fiados anteriores menos cobros anteriores).
        public decimal DeudaAntes { get; set; }

        public bool EsPagoParcial { get { return PagoEnElMomento > 0 || IdVentaPagadaAparte.HasValue; } }
        public decimal TotalDeLaCompra { get { return Total + TotalPagadoAparte; } }
        public decimal SeSumoALaDeuda { get { return Total - PagoEnElMomento; } }
        public decimal DeudaDespues { get { return DeudaAntes + SeSumoALaDeuda; } }

        // Tres renglones cortos (el cliente y el total ya están en la fila del historial):
        // 1. la respuesta a "¿fió todo o pagó una parte?";
        // (lo entregado con "PAGA AHORA" tiene su propia fila "Entregado al fiar" en el historial: se avisa para no sumarlo dos veces)
        public string Veredicto
        {
            get
            {
                if (PagoEnElMomento > 0) return "Pago parcial (lo entregado está en la fila \"Entregado al fiar\")";
                return EsPagoParcial ? "Pago parcial" : "Fió el total de la compra";
            }
        }

        // 2. qué pagó en el momento y qué quedó fiado;
        public string QuePago
        {
            get
            {
                if (PagoEnElMomento > 0)
                    return "Entregó " + PagoEnElMomento.ToString("C2") + " con " + MetodoPagoEnElMomento +
                           " y fió " + SeSumoALaDeuda.ToString("C2");
                if (IdVentaPagadaAparte.HasValue)
                    return "Fió " + Total.ToString("C2") + " y pagó " + TotalPagadoAparte.ToString("C2") + " con " +
                           MetodoPagadoAparte + " (venta N.º " + IdVentaPagadaAparte.Value + ")";
                return "No entregó nada: se sumaron " + Total.ToString("C2") + " a la deuda";
            }
        }

        // 3. cómo le quedó la cuenta al cliente.
        public string Cuenta
        {
            get
            {
                string despues = DeudaDespues < 0
                    ? "le quedó a favor " + (-DeudaDespues).ToString("C2")
                    : "le quedó debiendo " + DeudaDespues.ToString("C2");
                return "Debía " + DeudaAntes.ToString("C2") + "  →  " + despues;
            }
        }
    }
}
