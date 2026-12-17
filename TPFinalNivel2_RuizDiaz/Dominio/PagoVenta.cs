using System;
using System.Collections.Generic;
using System.Linq;

namespace Dominio
{
    // Una parte del pago de una venta: lo que se paga con UN medio de pago.
    //
    //   MontoBase  = parte del subtotal de productos que se paga con este medio (las partes de una venta suman el subtotal).
    //   Porcentaje = recargo (+) o descuento (-) del medio, tal como estaba al cobrar.
    //   Recargo    = MontoBase * Porcentaje / 100, redondeado a 2 decimales (solo sobre ESTA parte, no sobre el total).
    //   Total      = MontoBase + Recargo = lo que entra a la caja por este medio.
    //
    // Las ventas anteriores a los pagos mixtos no guardaron el subtotal de cada medio: se las lee como una sola parte con
    // EsHistorica = true (Total y medio son los de siempre; MontoBase y Recargo no se conocen y quedan en Total y 0).
    public class PagoVenta
    {
        public int Orden { get; set; }
        public int IdMetodo { get; set; }
        public string Metodo { get; set; }
        public decimal MontoBase { get; set; }
        public decimal Porcentaje { get; set; }
        public decimal Recargo { get; set; }
        public decimal Total { get; set; }
        public bool EsHistorica { get; set; }

        // "Mercado Pago (+10%)": el nombre con su recargo o descuento, solo si lo tiene.
        public string Descripcion
        {
            get
            {
                string nombre = string.IsNullOrWhiteSpace(Metodo) ? "(sin método)" : Metodo;
                if (Porcentaje == 0m)
                    return nombre;

                return nombre + " (" + (Porcentaje > 0 ? "+" : "") + Porcentaje.ToString("0.##") + "%)";
            }
        }

        public override string ToString()
        {
            return Descripcion + ": " + Total.ToString("N2");
        }

        // "Efectivo + Mercado Pago": los medios de una venta, en el orden en que se cargaron.
        public static string NombresDeMedios(IEnumerable<PagoVenta> pagos)
        {
            if (pagos == null)
                return string.Empty;

            return string.Join(" + ", pagos.OrderBy(p => p.Orden).Select(p => string.IsNullOrWhiteSpace(p.Metodo) ? "(sin método)" : p.Metodo));
        }
    }
}
