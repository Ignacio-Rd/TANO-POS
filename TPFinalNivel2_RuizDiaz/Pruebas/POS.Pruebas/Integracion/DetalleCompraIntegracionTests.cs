using System.Collections.Generic;
using Dominio;
using Negocio_;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // El detalle de una compra se lee desde la capa de negocio, que ya no muestra mensajes en pantalla:
    // si algo falla, el error sube a la pantalla que llamó y es ella quien lo muestra.
    [TestFixture]
    [Category("Integracion")]
    public class DetalleCompraIntegracionTests : BaseIntegracion
    {
        [Test]
        public void ListaDetalle_DevuelveLosProductosDeLaCompra()
        {
            string codigo = CodigoUnico();
            CrearArticulo(codigo, "Articulo de detalle", precio: 100m, costo: 60m, stock: 0);
            int proveedor = CrearProveedor();

            var lista = new List<DetalleCompra>
            {
                new DetalleCompra { IdProducto = codigo, Cantidad = 4, PrecioCosto = 60m, Monto = 240m }
            };
            int idCompra = new ClienteNegocio().GuardarCompraFinal(proveedor, lista, 0m, 240m);

            List<DetalleCompra> detalle = new PagoAProveedoresNegocio().listadetalle(idCompra);

            Assert.That(detalle, Has.Count.EqualTo(1));
            Assert.That(detalle[0].IdProducto, Is.EqualTo(codigo));
            Assert.That(detalle[0].Cantidad, Is.EqualTo(4));
            Assert.That(detalle[0].PrecioCosto, Is.EqualTo(60m));
            Assert.That(detalle[0].Monto, Is.EqualTo(240m));
        }

        [Test]
        public void ListaDetalle_DeUnaCompraQueNoExiste_DevuelveListaVacia()
        {
            Assert.That(new PagoAProveedoresNegocio().listadetalle(int.MaxValue), Is.Empty);
        }
    }
}
