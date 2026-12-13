using System.Collections.Generic;
using Dominio;
using Negocio_;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // Regresión: el detalle de una compra y el detalle de un fiado unían con ARTICULOS usando
    // CAST(codigo AS VARCHAR) a ambos lados. VARCHAR sin largo mide 30 caracteres, así que dos códigos largos que
    // coincidían en los primeros 30 se mezclaban y el detalle salía con renglones de más (y además el CAST impedía usar índices).
    [TestFixture]
    [Category("Integracion")]
    public class JoinPorCodigoIntegracionTests : BaseIntegracion
    {
        // Dos códigos de 40 caracteres que solo se diferencian después del carácter 30.
        private static string CodigoLargo(char ultimo)
        {
            return new string('Z', 39) + ultimo;
        }

        [Test]
        public void DetalleDeCompra_ConCodigosLargosParecidos_NoMezclaArticulos()
        {
            string a = CodigoLargo('A'), b = CodigoLargo('B');
            CrearArticulo(a, "Largo A", precio: 10m, costo: 5m, stock: 0);
            CrearArticulo(b, "Largo B", precio: 20m, costo: 8m, stock: 0);
            int proveedor = CrearProveedor();

            var lista = new List<DetalleCompra>
            {
                new DetalleCompra { IdProducto = a, Cantidad = 2, PrecioCosto = 5m, Monto = 10m }
            };
            int idCompra = new ClienteNegocio().GuardarCompraFinal(proveedor, lista, 0m, 10m);

            List<DetalleCompra> detalle = new PagoAProveedoresNegocio().listadetalle(idCompra);

            Assert.That(detalle, Has.Count.EqualTo(1), "el renglón no debe repetirse por otro artículo de código parecido");
            Assert.That(detalle[0].NombreProducto, Is.EqualTo("Largo A"));
        }

        [Test]
        public void DetalleDeFiado_ConCodigosLargosParecidos_TraeElNombreDelArticuloCorrecto()
        {
            string a = CodigoLargo('A'), b = CodigoLargo('B');
            CrearArticulo(a, "Largo A", precio: 10m, costo: 5m, stock: 0);
            CrearArticulo(b, "Largo B", precio: 20m, costo: 8m, stock: 0);
            int cliente = CrearCliente();
            int venta = Insertar("INSERT INTO Ventas (Fecha, Total, id_metodo, IdCliente) VALUES (GETDATE(), 20, @m, @c)",
                                 P("@m", IdMetodo("FIADO")), P("@c", cliente));
            Ejecutar("INSERT INTO DETALLE_COMPRAS_FIADO (IdVenta, IdProducto, Cantidad, PrecioCostoUnitario, PrecioVentaUnitario) " +
                     "VALUES (@v, @p, 2, 5, 10)", P("@v", venta), P("@p", b));

            var detalle = new ClienteNegocio().ObtenerDetalleFiadoPorIdVenta(venta);

            Assert.That(detalle, Has.Count.EqualTo(1));
            Assert.That(detalle[0].NombreProducto, Is.EqualTo("Largo B"));
        }
    }
}
