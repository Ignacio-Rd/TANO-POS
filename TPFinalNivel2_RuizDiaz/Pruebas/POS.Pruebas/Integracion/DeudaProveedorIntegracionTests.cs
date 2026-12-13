using System;
using System.Linq;
using Dominio;
using Negocio_;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // La deuda y las compras de un proveedor se buscan por su ID, no por su nombre: el nombre puede repetirse
    // (en bases que ya tenían dos proveedores con el mismo nombre se mezclaban sus compras y su deuda).
    [TestFixture]
    [Category("Integracion")]
    public class DeudaProveedorIntegracionTests : BaseIntegracion
    {
        private static int ProveedorConNombre(string nombre)
        {
            return Insertar("INSERT INTO PROVEEDORES (Nombre, Estado) VALUES (@n, 1)", P("@n", nombre));
        }

        private static int Compra(int proveedor, decimal total)
        {
            return Insertar("INSERT INTO COMPRAS (IdProveedor, Fecha, TotalCompra) VALUES (@p, GETDATE(), @t)",
                            P("@p", proveedor), P("@t", total));
        }

        private static void Pago(int proveedor, int? compra, decimal monto)
        {
            Ejecutar("INSERT INTO PAGOS_PROVEEDORES (IdProveedor, IdCompra, Monto, Fecha, IdMetodoPago) VALUES (@p, @c, @m, GETDATE(), @metodo)",
                     P("@p", proveedor), P("@c", compra), P("@m", monto), P("@metodo", IdMetodo("Efectivo")));
        }

        [Test]
        public void Deuda_ConDosProveedoresDelMismoNombre_NoSeMezclan()
        {
            string nombre = "Proveedor repetido " + CodigoUnico();
            int a = ProveedorConNombre(nombre);
            int b = ProveedorConNombre(nombre);

            int compraA = Compra(a, 1000m);
            Pago(a, compraA, 400m);          // A debe 600
            int compraB = Compra(b, 250m);
            Pago(b, compraB, 0m);            // B debe 250

            var negocio = new PagoAProveedoresNegocio();

            Assert.That(negocio.obtenerDeudaProveedor(a), Is.EqualTo(600m));
            Assert.That(negocio.obtenerDeudaProveedor(b), Is.EqualTo(250m));
        }

        [Test]
        public void Deuda_RestaLosPagosSueltosQueNoEstanAtadosAUnaCompra()
        {
            int proveedor = CrearProveedor();
            int compra = Compra(proveedor, 800m);
            Pago(proveedor, compra, 100m);
            Pago(proveedor, null, 300m);     // pago para "bajar la deuda", sin compra asociada

            Assert.That(new PagoAProveedoresNegocio().obtenerDeudaProveedor(proveedor), Is.EqualTo(400m));
        }

        [Test]
        public void Deuda_DeUnProveedorSinMovimientos_EsCero()
        {
            int proveedor = CrearProveedor();

            Assert.That(new PagoAProveedoresNegocio().obtenerDeudaProveedor(proveedor), Is.EqualTo(0m));
        }

        [Test]
        public void ComprasDelProveedor_SoloDevuelveLasDeEseProveedor_AunqueComparteNombre()
        {
            string nombre = "Proveedor repetido " + CodigoUnico();
            int a = ProveedorConNombre(nombre);
            int b = ProveedorConNombre(nombre);
            int compraA = Compra(a, 100m);
            Pago(a, compraA, 100m);
            int compraB = Compra(b, 200m);
            Pago(b, compraB, 50m);

            var delA = new PagoAProveedoresNegocio().buscarSoloPorProveedor(a);
            var delBHoy = new PagoAProveedoresNegocio().buscarPorProveedorYFecha(DateTime.Today, b);
            var delBOtroDia = new PagoAProveedoresNegocio().buscarPorProveedorYFecha(DateTime.Today.AddDays(-30), b);

            Assert.That(delA.Select(c => c.Compra.Id), Is.EquivalentTo(new[] { compraA }));
            Assert.That(delBHoy.Select(c => c.Compra.Id), Is.EquivalentTo(new[] { compraB }));
            Assert.That(delBOtroDia, Is.Empty);
        }

        // ---------- Alta de proveedores ----------

        [Test]
        public void AgregarProveedor_ConUnNombreQueYaExiste_LanzaErrorYNoLoDuplica()
        {
            string nombre = "Proveedor unico " + CodigoUnico();
            var negocio = new ProveedorNegocio();
            negocio.agregar(new Proveedor { Nombre = nombre });

            // Misma palabra con otras mayúsculas y espacios de más: es el mismo proveedor.
            Assert.Throws<InvalidOperationException>(() =>
                negocio.agregar(new Proveedor { Nombre = "  " + nombre.ToUpperInvariant() + "  " }));

            Assert.That(Escalar<int>("SELECT COUNT(*) FROM PROVEEDORES WHERE LTRIM(RTRIM(Nombre)) = @n", P("@n", nombre)), Is.EqualTo(1));
        }

        [Test]
        public void AgregarProveedor_SinNombre_LanzaArgumentException()
        {
            Assert.Throws<ArgumentException>(() => new ProveedorNegocio().agregar(new Proveedor { Nombre = "   " }));
        }

        [Test]
        public void AgregarProveedor_GuardaElNombreSinEspaciosDeLosCostados()
        {
            string nombre = "Proveedor nuevo " + CodigoUnico();

            new ProveedorNegocio().agregar(new Proveedor { Nombre = "  " + nombre + "  " });

            Assert.That(new ProveedorNegocio().ExisteNombre(nombre), Is.True);
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM PROVEEDORES WHERE Nombre = @n", P("@n", nombre)), Is.EqualTo(1));
        }
    }
}
