using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Dominio
{
   public class Ventas
    {

        public int Id { get; set; }

        public DateTime Fecha { get; set; }

        public decimal Total { get; set; }

        public int Id_metodo { get; set; }

        public Metodo_de_pago metododepago { get; set; }

        public int? IdCliente { get; set; }

        // Qué es la fila: "Venta", "Venta fiada", "Cobro de deuda" o "Entregado al fiar" (las listas del historial mezclan
        // ventas y cobros).
        public string Tipo
        {
            get
            {
                if (EsCobroDeuda) return EsEntregadoAlFiar ? TipoEntregadoAlFiar : TipoCobroDeuda;
                return EsFiado ? TipoVentaFiada : TipoVenta;
            }
        }

        public const string TipoVenta = "Venta";
        public const string TipoVentaFiada = "Venta fiada";
        public const string TipoCobroDeuda = "Cobro de deuda";
        public const string TipoEntregadoAlFiar = "Entregado al fiar";

        // En un cobro: lo entregó al fiar una compra ("PAGA AHORA"), no es un pago de deuda vieja. Es la misma plata que
        // muestra el detalle de esa venta fiada (misma hora): se marca aparte para que no se cuente dos veces.
        [System.ComponentModel.Browsable(false)]
        public bool EsEntregadoAlFiar { get; set; }

        // Nombre del deudor en las ventas fiadas y en los cobros de deuda; vacío en las ventas comunes.
        public string Cliente { get; set; }

        // Una venta fiada tiene FIADO como medio de pago (el fiado no se mezcla con el pago mixto).
        [System.ComponentModel.Browsable(false)]
        public bool EsFiado
        {
            get
            {
                if (EsCobroDeuda) return false;
                if (Pagos != null && Pagos.Count > 0)
                    return Pagos.Any(p => string.Equals(p.Metodo, "FIADO", StringComparison.OrdinalIgnoreCase));
                return metododepago != null && string.Equals(metododepago.MetodoPago, "FIADO", StringComparison.OrdinalIgnoreCase);
            }
        }

        // Las listas por fecha mezclan ventas con cobros de deudores (tablas distintas, ids que se pueden repetir).
        // Un cobro NO es una venta y no se puede borrar como tal.
        [System.ComponentModel.Browsable(false)]
        public bool EsCobroDeuda { get; set; }

        // Cómo se pagó: una parte por medio de pago (una sola en las ventas de siempre, varias en un pago mixto).
        // En una venta mixta, Id_metodo es el medio de mayor importe y metododepago.MetodoPago los nombra a todos ("Efectivo + Mercado Pago").
        [System.ComponentModel.Browsable(false)]
        public List<PagoVenta> Pagos { get; set; } = new List<PagoVenta>();

        [System.ComponentModel.Browsable(false)]
        public bool EsPagoMixto { get { return Pagos != null && Pagos.Count > 1; } }

        // En una venta fiada: lo que el cliente entregó en el momento de fiar ("PAGA AHORA"). Se guarda aparte, como un
        // cobro de su deuda (con su medio de pago), así que esa plata ya figura en el historial en la fila del cobro.
        [System.ComponentModel.Browsable(false)]
        public decimal PagadoAlFiar { get; set; }

        public const string MedioFiado = "FIADO";

        // Lo que la fila aporta a cada medio de pago en los totales del historial: una entrada por parte del pago (una venta
        // con Efectivo y Mercado Pago aporta a los dos). Del FIADO se descuenta lo pagado al fiar: si de una compra de
        // $ 2.400 entregó $ 1.000 en efectivo, al fiado van $ 1.400 y los $ 1.000 van al efectivo por la fila del cobro.
        public IEnumerable<KeyValuePair<string, decimal>> ImportesPorMedio()
        {
            if (Pagos != null && Pagos.Count > 0)
            {
                foreach (PagoVenta pago in Pagos)
                {
                    string medio = string.IsNullOrWhiteSpace(pago.Metodo) ? "(sin método)" : pago.Metodo;
                    decimal importe = pago.Total;
                    if (!EsCobroDeuda && string.Equals(medio, MedioFiado, StringComparison.OrdinalIgnoreCase))
                    {
                        medio = MedioFiado;
                        importe = Math.Max(0m, importe - PagadoAlFiar);
                    }
                    yield return new KeyValuePair<string, decimal>(medio, importe);
                }
            }
            else
            {
                string nombre = metododepago != null ? metododepago.MetodoPago : null;
                string medio = string.IsNullOrWhiteSpace(nombre) ? "(sin método)" : nombre;
                decimal importe = Total;
                if (!EsCobroDeuda && string.Equals(medio, MedioFiado, StringComparison.OrdinalIgnoreCase))
                {
                    medio = MedioFiado;
                    importe = Math.Max(0m, importe - PagadoAlFiar);
                }
                yield return new KeyValuePair<string, decimal>(medio, importe);
            }
        }

    }
}
