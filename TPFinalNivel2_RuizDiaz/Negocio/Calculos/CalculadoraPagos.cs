using System;
using System.Collections.Generic;
using System.Linq;
using Dominio;

namespace Negocio_.Calculos
{
    // Una parte del pago pedida por el cajero: "tanto del subtotal con este medio".
    // Porcentaje y Metodo los completa quien arma el cobro (la pantalla desde la lista de métodos, el guardado desde la base).
    public class PagoSolicitado
    {
        public int IdMetodo { get; set; }
        public string Metodo { get; set; }
        public decimal Porcentaje { get; set; }
        public decimal MontoBase { get; set; }
    }

    public class ResultadoPagos
    {
        public List<PagoVenta> Pagos { get; set; } = new List<PagoVenta>();

        // Suma de las partes sin recargo (= subtotal de la venta).
        public decimal Subtotal { get; set; }

        // Suma de los recargos (o descuentos, si es negativo) de cada parte.
        public decimal Recargo { get; set; }

        // Lo que se cobra en total: Subtotal + Recargo = suma exacta de los totales de cada parte.
        public decimal Total { get; set; }

        // Medio con mayor importe (a igual importe, el primero que se cargó). Es el que queda en Ventas.id_metodo.
        public int IdMetodoPrincipal { get; set; }
    }

    // Cuentas del pago de una venta con uno o varios medios, sin base de datos.
    //
    // Reglas:
    //  - Cada parte se expresa como porción del SUBTOTAL de productos (sin recargos). Las porciones tienen que sumar
    //    exactamente ese subtotal.
    //  - El recargo/descuento de un medio se aplica SOLO sobre su porción: Recargo = Redondear(porción * porcentaje / 100).
    //  - Total de la parte = porción + recargo. El total cobrado es la suma de los totales de las partes: como cada
    //    parte ya está redondeada a 2 decimales, la suma cierra exacta (no hay centavos que "sobren" o "falten").
    //  - Si el mismo medio se carga dos veces, se suman las porciones ANTES de calcular el recargo (una sola parte por medio).
    public static class CalculadoraPagos
    {
        private const MidpointRounding Redondeo = MidpointRounding.AwayFromZero;

        // Todos los importes de dinero se guardan con 2 decimales, mitades hacia arriba (igual que SQL Server).
        public static decimal Redondear(decimal importe)
        {
            return Math.Round(importe, 2, Redondeo);
        }

        // Recargo (o descuento, si el porcentaje es negativo) de una porción.
        public static decimal Recargo(decimal montoBase, decimal porcentaje)
        {
            return Redondear(montoBase * porcentaje / 100m);
        }

        // Cuánto del subtotal falta asignar a algún medio (nunca negativo).
        public static decimal SaldoRestante(decimal subtotal, IEnumerable<decimal> porciones)
        {
            decimal asignado = (porciones ?? Enumerable.Empty<decimal>()).Sum();
            return Math.Max(0m, Redondear(subtotal) - Redondear(asignado));
        }

        // Calcula cada parte y el total. Lanza ArgumentException (con un mensaje para el cajero) si el reparto no es válido.
        public static ResultadoPagos Calcular(decimal subtotal, IEnumerable<PagoSolicitado> pagos)
        {
            if (pagos == null)
                throw new ArgumentNullException(nameof(pagos));

            List<PagoSolicitado> lista = pagos.ToList();
            if (lista.Count == 0)
                throw new ArgumentException("Hay que indicar con qué medio de pago se cobra.", nameof(pagos));
            if (lista.Any(p => p == null))
                throw new ArgumentException("Hay una parte del pago sin datos.", nameof(pagos));

            foreach (PagoSolicitado p in lista)
            {
                if (p.MontoBase <= 0m)
                    throw new ArgumentException("Cada medio de pago tiene que cobrar un importe mayor a cero.", nameof(pagos));
                if (p.MontoBase != Redondear(p.MontoBase))
                    throw new ArgumentException("Los importes se cargan con hasta 2 decimales.", nameof(pagos));
            }

            decimal subtotalRedondeado = Redondear(subtotal);
            decimal asignado = lista.Sum(p => p.MontoBase);
            if (asignado != subtotalRedondeado)
            {
                decimal diferencia = subtotalRedondeado - asignado;
                throw new ArgumentException(diferencia > 0
                    ? "Faltan asignar " + diferencia.ToString("N2") + " de la venta a algún medio de pago."
                    : "Los medios de pago suman " + (-diferencia).ToString("N2") + " de más.", nameof(pagos));
            }

            List<PagoVenta> partes = Partes(lista);

            PagoVenta principal = partes.OrderByDescending(p => p.Total).ThenBy(p => p.Orden).First();

            return new ResultadoPagos
            {
                Pagos = partes,
                Subtotal = subtotalRedondeado,
                Recargo = partes.Sum(p => p.Recargo),
                Total = partes.Sum(p => p.Total),
                IdMetodoPrincipal = principal.IdMetodo
            };
        }

        // Las partes de lo pedido hasta ahora, sin exigir que ya sumen el subtotal (sirve para mostrar el avance mientras
        // el cajero va cargando medios). Una parte por medio, en el orden en que apareció cada uno.
        public static List<PagoVenta> Partes(IEnumerable<PagoSolicitado> pagos)
        {
            var partes = new List<PagoVenta>();
            foreach (var grupo in (pagos ?? Enumerable.Empty<PagoSolicitado>()).GroupBy(p => p.IdMetodo))
            {
                PagoSolicitado primero = grupo.First();
                decimal montoBase = grupo.Sum(p => p.MontoBase);
                decimal recargo = Recargo(montoBase, primero.Porcentaje);

                partes.Add(new PagoVenta
                {
                    Orden = partes.Count + 1,
                    IdMetodo = primero.IdMetodo,
                    Metodo = primero.Metodo,
                    MontoBase = montoBase,
                    Porcentaje = primero.Porcentaje,
                    Recargo = recargo,
                    Total = montoBase + recargo
                });
            }
            return partes;
        }

        // Una sola parte con el importe total ya conocido (las ventas de siempre: un medio, un total).
        // El total se redondea a 2 decimales como lo guardaría SQL Server, y el recargo es la diferencia con el subtotal,
        // así la parte siempre cumple Total = MontoBase + Recargo.
        public static PagoVenta ParteUnica(int idMetodo, string metodo, decimal porcentaje, decimal subtotal, decimal total)
        {
            decimal montoBase = Redondear(subtotal);
            decimal totalRedondeado = Redondear(total);

            return new PagoVenta
            {
                Orden = 1,
                IdMetodo = idMetodo,
                Metodo = metodo,
                MontoBase = montoBase,
                Porcentaje = porcentaje,
                Recargo = totalRedondeado - montoBase,
                Total = totalRedondeado
            };
        }
    }
}
