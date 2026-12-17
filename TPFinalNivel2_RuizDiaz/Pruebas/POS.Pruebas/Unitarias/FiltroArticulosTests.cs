using System.Collections.Generic;
using System.Linq;
using Dominio;
using Negocio_.Calculos;
using NUnit.Framework;

namespace POS.Pruebas.Unitarias
{
    // Pantalla "Artículos": filtro por código y filtro por nombre (o marca), solos o juntos.
    [TestFixture]
    [Category("Unitaria")]
    public class FiltroArticulosTests
    {
        private static Articulos Art(string codigo, string nombre, string marca)
        {
            return new Articulos { codigo = codigo, Nombre = nombre, Marca = marca == null ? null : new Marca { Descripcion = marca } };
        }

        private static readonly List<Articulos> Lista = new List<Articulos>
        {
            Art("DEMO001", "Coca-Cola 500ml", "Coca-Cola"),
            Art("DEMO002", "Coca-Cola 1,5L", "Coca-Cola"),
            Art("DEMO011", "Arroz 1kg", "Varios"),
            Art("7790001", "Alfajor triple", "Arcor"),
            Art(null, null, null)                       // datos incompletos: no tiene que romper
        };

        private static string[] Codigos(IEnumerable<Articulos> r) { return r.Select(a => a.codigo).ToArray(); }

        [Test]
        public void PorCodigo_BuscaParteDelCodigo_SinImportarMayusculas()
        {
            Assert.That(Codigos(FiltroArticulos.Filtrar(Lista, "demo01", "")), Is.EqualTo(new[] { "DEMO011" }));
            Assert.That(Codigos(FiltroArticulos.Filtrar(Lista, "7", "")), Is.EqualTo(new[] { "7790001" }), "desde el primer carácter");
            Assert.That(Codigos(FiltroArticulos.Filtrar(Lista, " 7790001 ", "")), Is.EqualTo(new[] { "7790001" }), "código escaneado con espacios");
        }

        [Test]
        public void PorNombre_BuscaEnNombreOMarca_DesdeTresLetras()
        {
            Assert.That(Codigos(FiltroArticulos.Filtrar(Lista, "", "arroz")), Is.EqualTo(new[] { "DEMO011" }));
            Assert.That(Codigos(FiltroArticulos.Filtrar(Lista, "", "ARCOR")), Is.EqualTo(new[] { "7790001" }), "por marca");
            Assert.That(FiltroArticulos.HayFiltro("", "ar"), Is.False, "con menos de 3 letras no filtra");
        }

        [Test]
        public void LosDosJuntos_QuedanLosQueCumplenAmbos()
        {
            Assert.That(Codigos(FiltroArticulos.Filtrar(Lista, "DEMO00", "coca")), Is.EqualTo(new[] { "DEMO001", "DEMO002" }));
            Assert.That(FiltroArticulos.Filtrar(Lista, "DEMO011", "coca"), Is.Empty);
        }

        [Test]
        public void SinFiltros_NoFiltra()
        {
            Assert.That(FiltroArticulos.HayFiltro("  ", ""), Is.False);
            Assert.That(FiltroArticulos.Filtrar(null, "x", "abc"), Is.Empty);
        }
    }
}
