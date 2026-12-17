using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Dominio
{
    public class InformeCaja
    {

        public decimal EfectivoVentas { get; set; }     // Ventas cash del día
        public decimal CobroDeudores { get; set; }      // Lo que pagaron de deudas viejas
        public decimal VentasFiadasNuevas { get; set; } // Lo que se llevaron sin pagar hoy
        // Lo que entregaron en el momento de fiar ("PAGA AHORA"). No es deuda vieja ni quedó fiado: ya está sumado
        // al efectivo y a cada medio de pago. Compras fiadas = VentasFiadasNuevas + EntregadoAlFiar.
        public decimal EntregadoAlFiar { get; set; }
        public decimal SaldoHistorico { get; set; }     // El total que me debe todo el mundo
        public decimal PagosAProveedores { get; set; } // Lo que salió de la caja
        public int VentasConPagoMixto { get; set; }     // Ventas pagadas con más de un medio (cada parte ya está en su medio)

        // Propiedad calculada: Lo que tenés que tener en la mano
        public decimal EfectivoTotalReal => EfectivoVentas;
        public List<MetodoResumen> DesgloseMetodos { get; set; } = new List<MetodoResumen>();
        public decimal GastosVariosEfectivo { get; set; }  // Gastos varios pagados en efectivo
        public decimal FondoInicialEfectivo { get; set; }

        // Efectivo que debería haber en caja: el fondo con el que se arrancó más el movimiento neto del período.
        // (TotalGeneralRecaudado sigue sin incluir el fondo: lo recaudado es solo lo que entró por ventas y cobros.)
        public decimal EfectivoNetoConFondo => FondoInicialEfectivo + EfectivoVentas;


        // Gastos varios y pagos a proveedores de TODOS los medios (efectivo y digitales): es lo que ya viene descontado
        // en TotalGeneralRecaudado, y se muestra aparte para que el número se pueda verificar.
        public decimal TotalGastosVarios => GastosVariosEfectivo + DesgloseMetodos.Sum(m => m.GastosVarios);
        public decimal TotalPagosProveedores => PagosAProveedores + DesgloseMetodos.Sum(m => m.PagosProveedores);

        // Neto de todos los medios que no son efectivo (Mercado Pago, transferencias, tarjetas…), ya con sus salidas descontadas.
        public decimal TotalMediosDigitales => DesgloseMetodos.Sum(m => m.Total);

        // En la clase InformeCaja
        public decimal TotalGeneralRecaudado
        {
            get
            {
                // Solo sumamos lo que ES DINERO REAL (Cash + Digital)
                decimal digital = DesgloseMetodos.Sum(x => x.Total);
                return EfectivoVentas + digital;
                // Nota: EfectivoVentas ya incluye CobroDeudores y resta PagosProveedores
            }
            }

    }

    public class MetodoResumen
    {
        public string Nombre { get; set; }
        public decimal Total { get; set; }
        public decimal GastosVarios { get; set; }       // Gastos varios con este método
        public decimal PagosProveedores { get; set; }   // Pagos proveedores con este método
        public decimal FondoInicial { get; set; }       // fondo_inicial de metodos_de_pago
    }
}
   
