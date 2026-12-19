using System;
using System.Linq;
using Negocios;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // Un artículo sin marca o sin rubro (cargado por fuera del programa, o de una base vieja) tiene que verse en Artículos,
    // encontrarse en la caja y contar como código existente en el alta. Antes las consultas usaban un JOIN que lo dejaba afuera.
    [TestFixture]
    [Category("Integracion")]
    public class ArticulosSinMarcaORubroIntegracionTests : BaseIntegracion
    {
        private string _sinMarca, _sinRubro, _completo;
        private int _idSinMarca, _idSinRubro, _rubro, _marca;
        private string _nombreRubro, _nombreMarca;

        [SetUp]
        public void Preparar()
        {
            string sufijo = Guid.NewGuid().ToString("N").Substring(0, 8);
            _nombreRubro = "Rubro SM " + sufijo;
            _nombreMarca = "Marca SM " + sufijo;
            _rubro = Insertar("INSERT INTO CATEGORIAS (Descripcion) VALUES (@d)", P("@d", _nombreRubro));
            _marca = Insertar("INSERT INTO MARCAS (Descripcion) VALUES (@d)", P("@d", _nombreMarca));

            _sinMarca = CodigoUnico(); _sinRubro = CodigoUnico(); _completo = CodigoUnico();
            _idSinMarca = CrearArticulo(_sinMarca, "SM sin marca", 150m, 90m, 4, idMarca: null, idCategoria: _rubro);
            _idSinRubro = CrearArticulo(_sinRubro, "SM sin rubro", 80m, 50m, 2, idMarca: _marca, idCategoria: null);
            CrearArticulo(_completo, "SM completo", 10m, 5m, 1, idMarca: _marca, idCategoria: _rubro);
        }

        [Test]
        public void Listar_IncluyeLosArticulosSinMarcaYSinRubro()
        {
            var lista = new ArticuloNegocio().listar();

            var sinMarca = lista.Single(a => a.Id == _idSinMarca);
            Assert.That(sinMarca.Marca.Id, Is.EqualTo(0));
            Assert.That(sinMarca.Marca.Descripcion, Is.EqualTo(ArticuloNegocio.SinMarca));
            Assert.That(sinMarca.Categoria.Descripcion, Is.EqualTo(_nombreRubro));
            Assert.That(sinMarca.Precio, Is.EqualTo(150m));
            Assert.That(sinMarca.Stock, Is.EqualTo(4));

            var sinRubro = lista.Single(a => a.Id == _idSinRubro);
            Assert.That(sinRubro.Categoria.Id, Is.EqualTo(0));
            Assert.That(sinRubro.Categoria.Descripcion, Is.EqualTo(ArticuloNegocio.SinRubro));
            Assert.That(sinRubro.Marca.Descripcion, Is.EqualTo(_nombreMarca));
        }

        [Test]
        public void Listar_NoRompeConCodigoNombreODescripcionNulos()
        {
            int id = Insertar("INSERT INTO ARTICULOS (Codigo, Nombre, Descripcion, IdMarca, IdCategoria, Precio, PrecioCosto, Stock) " +
                              "VALUES (NULL, NULL, NULL, NULL, NULL, NULL, 0, 0)");

            var articulo = new ArticuloNegocio().listar().Single(a => a.Id == id);

            Assert.That(articulo.codigo, Is.Empty);
            Assert.That(articulo.Nombre, Is.Empty);
            Assert.That(articulo.Precio, Is.EqualTo(0m));
        }

        [Test]
        public void ObtenerPorCodigo_EncuentraElArticuloSinMarca()
        {
            var articulo = new ArticuloNegocio().Obtener_Por_Codigo(_sinMarca, true).Single();

            Assert.That(articulo.Id, Is.EqualTo(_idSinMarca));
            Assert.That(articulo.Nombre, Is.EqualTo("SM sin marca"));
            Assert.That(articulo.Precio, Is.EqualTo(150m));
            Assert.That(articulo.PrecioCosto, Is.EqualTo(90m));
        }

        [Test]
        public void ObtenerCompleto_PorCodigoYPorId_TraeLosArticulosSinMarcaOSinRubro()
        {
            var negocio = new ArticuloNegocio();

            Assert.That(negocio.ObtenerCompletoPorCodigo(_sinMarca).Id, Is.EqualTo(_idSinMarca));
            Assert.That(negocio.ObtenerCompletoPorId(_idSinRubro).codigo, Is.EqualTo(_sinRubro));
        }

        [Test]
        public void Alta_UnCodigoDeArticuloSinMarcaCuentaComoExistente()
        {
            Assert.That(new ArticuloNegocio().Obtener_Por_Codigo_Altas(" " + _sinMarca + " "), Is.True);
            Assert.That(new ArticuloNegocio().Obtener_Por_Codigo_Altas(CodigoUnico()), Is.False);
        }

        [Test]
        public void BuscarRubro_IncluyeLosDelRubroSinMarca_yBuscarMarcaLosDeLaMarcaSinRubro()
        {
            var negocio = new ArticuloNegocio();

            var delRubro = negocio.buscarrubro(_nombreRubro).Select(a => a.codigo).ToList();
            var deLaMarca = negocio.buscarmarca(_nombreMarca).Select(a => a.codigo).ToList();

            Assert.That(delRubro, Is.EquivalentTo(new[] { _sinMarca, _completo }));
            Assert.That(deLaMarca, Is.EquivalentTo(new[] { _sinRubro, _completo }));
        }

        [Test]
        public void BuscarMarca_TraeLosIdsDeMarcaYRubro()
        {
            // Antes la búsqueda dejaba Marca.Id y Categoria.Id en 0.
            var articulo = new ArticuloNegocio().buscarmarca(_nombreMarca).Single(a => a.codigo == _completo);

            Assert.That(articulo.Marca.Id, Is.EqualTo(_marca));
            Assert.That(articulo.Categoria.Id, Is.EqualTo(_rubro));
        }

        [Test]
        public void Filtrar_PorMarcaONombre_IncluyeArticulosSinRubro()
        {
            var negocio = new ArticuloNegocio();

            Assert.That(negocio.filtrar("Marca", "Contiene", _nombreMarca).Select(a => a.Id), Does.Contain(_idSinRubro));
            Assert.That(negocio.filtrar("Nombre", "Comienza con", "SM sin marca").Select(a => a.Id), Does.Contain(_idSinMarca));
        }
    }
}
