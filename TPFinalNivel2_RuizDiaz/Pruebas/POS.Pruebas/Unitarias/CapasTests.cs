using System.Linq;
using NUnit.Framework;

namespace POS.Pruebas.Unitarias
{
    // La capa de negocio no debe mostrar cuadros de diálogo: si falla algo lanza el error y la pantalla decide qué mostrar.
    // Antes un MessageBox dentro de la consulta del detalle de compra tragaba el error y devolvía una lista vacía,
    // como si la compra no tuviera productos.
    [TestFixture]
    [NUnit.Framework.Category("Unitaria")]
    public class CapasTests
    {
        [Test]
        public void Negocio_NoUsaWindowsForms()
        {
            var referencias = typeof(Negocio_.ClienteNegocio).Assembly.GetReferencedAssemblies().Select(r => r.Name);

            Assert.That(referencias, Does.Not.Contain("System.Windows.Forms"),
                "La capa de negocio no debe usar MessageBox ni controles: que el error suba a la pantalla.");
        }

        [Test]
        public void Dominio_NoUsaWindowsForms()
        {
            var referencias = typeof(Dominio.Articulos).Assembly.GetReferencedAssemblies().Select(r => r.Name);

            Assert.That(referencias, Does.Not.Contain("System.Windows.Forms"));
        }
    }
}
