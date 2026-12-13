using System;
using System.Collections.Generic;
using Negocios;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // La caja abre la pantalla de modificación con un artículo leído de la base: tiene que traer TODO (marca y rubro con su id)
    // para que la pantalla pueda elegirlos en los combos y para que Modificar pueda guardarlos.
    // Limpian a mano lo que crean (no usan el rollback automático).
    [TestFixture]
    [NUnit.Framework.Category("Integracion")]
    public class ModificarDesdeCajaIntegracionTests : BaseConexion
    {
        private readonly List<int> _articulos = new List<int>();
        private int _marca;
        private int _rubro;

        [SetUp]
        public void Preparar()
        {
            _articulos.Clear();
            string sufijo = Guid.NewGuid().ToString("N").Substring(0, 8);
            _marca = Insertar("INSERT INTO MARCAS (Descripcion) VALUES (@d)", P("@d", "Marca QA " + sufijo));
            _rubro = Insertar("INSERT INTO CATEGORIAS (Descripcion) VALUES (@d)", P("@d", "Rubro QA " + sufijo));
        }

        [TearDown]
        public void Limpiar()
        {
            foreach (int id in _articulos)
            {
                // Modificar un precio deja una fila en el historial de cambios de precios: no puede quedar de residuo.
                Ejecutar("IF OBJECT_ID('dbo.AJUSTES_PRECIOS_DETALLE','U') IS NOT NULL AND OBJECT_ID('dbo.AJUSTES_PRECIOS','U') IS NOT NULL " +
                         "BEGIN " +
                         "DELETE FROM AJUSTES_PRECIOS WHERE Id IN (SELECT IdAjuste FROM AJUSTES_PRECIOS_DETALLE WHERE IdArticulo = @a); " +
                         "DELETE FROM AJUSTES_PRECIOS_DETALLE WHERE IdArticulo = @a; " +
                         "END", P("@a", id));
                Ejecutar("DELETE FROM ARTICULOS WHERE Id = @a", P("@a", id));
            }

            Ejecutar("DELETE FROM MARCAS WHERE Id = @m", P("@m", _marca));
            Ejecutar("DELETE FROM CATEGORIAS WHERE Id = @c", P("@c", _rubro));
        }

        private int NuevoArticulo(string codigo, decimal precio, decimal costo, int stock)
        {
            int id = CrearArticulo(codigo, "Articulo " + codigo, precio, costo, stock, _marca, _rubro);
            _articulos.Add(id);
            return id;
        }

        [Test]
        public void ObtenerCompletoPorCodigo_TraeTodosLosDatosConMarcaYRubroConId()
        {
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, 150.50m, 90m, 12);

            var articulo = new ArticuloNegocio().ObtenerCompletoPorCodigo(codigo);

            Assert.That(articulo, Is.Not.Null);
            Assert.That(articulo.Id, Is.EqualTo(id));
            Assert.That(articulo.codigo, Is.EqualTo(codigo));
            Assert.That(articulo.Nombre, Is.EqualTo("Articulo " + codigo));
            Assert.That(articulo.Descripcion, Is.EqualTo("articulo de prueba"));
            Assert.That(articulo.Precio, Is.EqualTo(150.50m));
            Assert.That(articulo.PrecioCosto, Is.EqualTo(90m));
            Assert.That(articulo.Stock, Is.EqualTo(12));
            Assert.That(articulo.Marca.Id, Is.EqualTo(_marca));
            Assert.That(articulo.Marca.Descripcion, Does.StartWith("Marca QA"));
            Assert.That(articulo.Categoria.Id, Is.EqualTo(_rubro));
            Assert.That(articulo.Categoria.Descripcion, Does.StartWith("Rubro QA"));
        }

        [Test]
        public void ObtenerCompletoPorId_DevuelveElMismoArticulo()
        {
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, 10m, 5m, 3);

            var articulo = new ArticuloNegocio().ObtenerCompletoPorId(id);

            Assert.That(articulo.codigo, Is.EqualTo(codigo));
            Assert.That(articulo.Marca.Id, Is.EqualTo(_marca));
        }

        [Test]
        public void ObtenerCompleto_DevuelveUnaCopiaNuevaCadaVez()
        {
            // Editarla no puede alterar lo que otra pantalla (por ejemplo la venta en curso) ya tiene cargado.
            string codigo = CodigoUnico();
            NuevoArticulo(codigo, 10m, 5m, 3);

            var negocio = new ArticuloNegocio();
            var primera = negocio.ObtenerCompletoPorCodigo(codigo);
            primera.Precio = 999m;
            var segunda = negocio.ObtenerCompletoPorCodigo(codigo);

            Assert.That(segunda, Is.Not.SameAs(primera));
            Assert.That(segunda.Precio, Is.EqualTo(10m));
        }

        [Test]
        public void ObtenerCompleto_SiNoExiste_DevuelveNull()
        {
            var negocio = new ArticuloNegocio();

            Assert.That(negocio.ObtenerCompletoPorCodigo("NO-EXISTE-" + Guid.NewGuid().ToString("N")), Is.Null);
            Assert.That(negocio.ObtenerCompletoPorId(-1), Is.Null);
            Assert.That(negocio.ObtenerCompletoPorCodigo("   "), Is.Null);
            Assert.That(negocio.ObtenerCompletoPorCodigo(null), Is.Null);
        }

        // ---------- Historial de cambios de precio ----------

        private static void ExigirTablasDelHistorial()
        {
            if (Escalar<int>("SELECT CASE WHEN OBJECT_ID('dbo.AJUSTES_PRECIOS','U') IS NOT NULL AND OBJECT_ID('dbo.AJUSTES_PRECIOS_DETALLE','U') IS NOT NULL THEN 1 ELSE 0 END") == 0)
                Assert.Ignore("Esta base de pruebas no tiene las tablas AJUSTES_PRECIOS (se crean con BaseDeDatos/CATALOGO_DB_RECUPERADA.sql).");
        }

        private int AjustesDe(int idArticulo)
        {
            return Escalar<int>("SELECT COUNT(*) FROM AJUSTES_PRECIOS_DETALLE WHERE IdArticulo = @a", P("@a", idArticulo));
        }

        private void BorrarHistorialDe(int idArticulo)
        {
            Ejecutar("DELETE FROM AJUSTES_PRECIOS WHERE Id IN (SELECT IdAjuste FROM AJUSTES_PRECIOS_DETALLE WHERE IdArticulo = @a); " +
                     "DELETE FROM AJUSTES_PRECIOS_DETALLE WHERE IdArticulo = @a", P("@a", idArticulo));
        }

        [Test]
        public void ModificarElPrecio_QuedaEnElHistorialDeCambiosDePrecios()
        {
            ExigirTablasDelHistorial();
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, 100m, 60m, 5);
            try
            {
                var negocio = new ArticuloNegocio();
                var articulo = negocio.ObtenerCompletoPorCodigo(codigo);
                articulo.Precio = 130m;
                negocio.Modificar(articulo);

                var ultimo = new Negocio_.AjustePreciosNegocio().UltimoAjuste();
                Assert.That(ultimo.TipoAjuste, Is.EqualTo(ArticuloNegocio.TipoAjusteModificacion));
                Assert.That(ultimo.Alcance, Does.Contain(codigo));
                Assert.That(ultimo.CantidadArticulos, Is.EqualTo(1));
                Assert.That(ultimo.Revertido, Is.False);

                var detalle = new Negocio_.AjustePreciosNegocio().Detalle(ultimo.Id).Rows[0];
                Assert.That(detalle["Codigo"], Is.EqualTo(codigo));
                Assert.That(detalle["PrecioAntes"], Is.EqualTo(100m));
                Assert.That(detalle["PrecioDespues"], Is.EqualTo(130m));
                Assert.That(detalle["CostoAntes"], Is.EqualTo(60m));
                Assert.That(detalle["CostoDespues"], Is.EqualTo(60m));
            }
            finally { BorrarHistorialDe(id); }
        }

        [Test]
        public void ModificarElCosto_TambienQuedaEnElHistorial()
        {
            ExigirTablasDelHistorial();
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, 100m, 60m, 5);
            try
            {
                var negocio = new ArticuloNegocio();
                var articulo = negocio.ObtenerCompletoPorCodigo(codigo);
                articulo.PrecioCosto = 75m;
                negocio.Modificar(articulo);

                Assert.That(AjustesDe(id), Is.EqualTo(1));
            }
            finally { BorrarHistorialDe(id); }
        }

        [Test]
        public void ModificarSoloStockONombre_NoDejaNadaEnElHistorial()
        {
            ExigirTablasDelHistorial();
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, 100m, 60m, 5);
            try
            {
                var negocio = new ArticuloNegocio();
                var articulo = negocio.ObtenerCompletoPorCodigo(codigo);
                articulo.Stock = 50;
                articulo.Nombre = "Otro nombre";
                negocio.Modificar(articulo);

                Assert.That(AjustesDe(id), Is.EqualTo(0));
                Assert.That(StockDe(codigo), Is.EqualTo(50));
            }
            finally { BorrarHistorialDe(id); }
        }

        [Test]
        public void ElCambioHechoAManoSePuedeDeshacerDesdeElInforme()
        {
            ExigirTablasDelHistorial();
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, 100m, 60m, 5);
            try
            {
                var negocio = new ArticuloNegocio();
                var articulo = negocio.ObtenerCompletoPorCodigo(codigo);
                articulo.Precio = 140m;
                negocio.Modificar(articulo);

                var resultado = new Negocio_.AjustePreciosNegocio().DeshacerUltimo();

                Assert.That(resultado.Revertidos, Is.EqualTo(1));
                Assert.That(PrecioDe(codigo), Is.EqualTo(100m));
            }
            finally { BorrarHistorialDe(id); }
        }

        [Test]
        public void ObtenerCompleto_PermiteModificarYVerLosCambios()
        {
            // El recorrido de la caja: leer, cambiar precio / costo / stock, guardar con Modificar y volver a leer.
            string codigo = CodigoUnico();
            NuevoArticulo(codigo, 100m, 60m, 5);

            var negocio = new ArticuloNegocio();
            var articulo = negocio.ObtenerCompletoPorCodigo(codigo);
            articulo.Precio = 120m;
            articulo.PrecioCosto = 70m;
            articulo.Stock = 20;
            articulo.Nombre = "Nombre nuevo";
            negocio.Modificar(articulo);

            var guardado = negocio.ObtenerCompletoPorCodigo(codigo);
            Assert.That(guardado.Precio, Is.EqualTo(120m));
            Assert.That(guardado.PrecioCosto, Is.EqualTo(70m));
            Assert.That(guardado.Stock, Is.EqualTo(20));
            Assert.That(guardado.Nombre, Is.EqualTo("Nombre nuevo"));
            Assert.That(guardado.Marca.Id, Is.EqualTo(_marca), "la marca no se pierde al modificar");
            Assert.That(guardado.Categoria.Id, Is.EqualTo(_rubro), "el rubro no se pierde al modificar");
        }
    }
}
