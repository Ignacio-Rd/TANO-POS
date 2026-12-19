using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using Negocios;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // Edición directa en la grilla de Artículos: cada método cambia UNA columna, con parámetros tipados, en una transacción.
    // Los cambios de precio quedan en el historial (como Modificar); el stock no.
    // Limpian a mano lo que crean (como ModificarDesdeCajaIntegracionTests): el historial y las fallas simuladas
    // con triggers no conviven bien con el rollback automático de BaseIntegracion.
    [TestFixture]
    [NUnit.Framework.Category("Integracion")]
    public class EdicionRapidaArticuloIntegracionTests : BaseConexion
    {
        private const string Trigger = "dbo.trg_prueba_falla_edicion_rapida";

        private readonly List<int> _articulos = new List<int>();
        private int _marca;
        private int _rubro;

        [SetUp]
        public void Preparar()
        {
            _articulos.Clear();
            QuitarTrigger();
            string sufijo = Guid.NewGuid().ToString("N").Substring(0, 8);
            _marca = Insertar("INSERT INTO MARCAS (Descripcion) VALUES (@d)", P("@d", "Marca ER " + sufijo));
            _rubro = Insertar("INSERT INTO CATEGORIAS (Descripcion) VALUES (@d)", P("@d", "Rubro ER " + sufijo));
        }

        [TearDown]
        public void Limpiar()
        {
            QuitarTrigger();
            foreach (int id in _articulos)
            {
                if (HayHistorial())
                    BorrarHistorialDe(id);
                Ejecutar("DELETE FROM ARTICULOS WHERE Id = @a", P("@a", id));
            }
            Ejecutar("DELETE FROM MARCAS WHERE Id = @m", P("@m", _marca));
            Ejecutar("DELETE FROM CATEGORIAS WHERE Id = @c", P("@c", _rubro));
        }

        private static void QuitarTrigger()
        {
            Ejecutar("IF OBJECT_ID('" + Trigger + "', 'TR') IS NOT NULL DROP TRIGGER " + Trigger);
        }

        private int NuevoArticulo(string codigo, decimal precio, decimal costo, int stock)
        {
            int id = CrearArticulo(codigo, "Articulo " + codigo, precio, costo, stock, _marca, _rubro);
            _articulos.Add(id);
            return id;
        }

        private static bool HayHistorial()
        {
            return Escalar<int>("SELECT CASE WHEN OBJECT_ID('dbo.AJUSTES_PRECIOS','U') IS NOT NULL AND OBJECT_ID('dbo.AJUSTES_PRECIOS_DETALLE','U') IS NOT NULL THEN 1 ELSE 0 END") == 1;
        }

        private static void ExigirHistorial()
        {
            if (!HayHistorial())
                Assert.Ignore("Esta base de pruebas no tiene las tablas AJUSTES_PRECIOS (se crean con BaseDeDatos/CATALOGO_DB_RECUPERADA.sql).");
        }

        private static int AjustesDe(int idArticulo)
        {
            return Escalar<int>("SELECT COUNT(*) FROM AJUSTES_PRECIOS_DETALLE WHERE IdArticulo = @a", P("@a", idArticulo));
        }

        private static void BorrarHistorialDe(int idArticulo)
        {
            Ejecutar("DELETE FROM AJUSTES_PRECIOS WHERE Id IN (SELECT IdAjuste FROM AJUSTES_PRECIOS_DETALLE WHERE IdArticulo = @a); " +
                     "DELETE FROM AJUSTES_PRECIOS_DETALLE WHERE IdArticulo = @a", P("@a", idArticulo));
        }

        private static decimal Columna(string columna, int id)
        {
            return Escalar<decimal>("SELECT CAST(" + columna + " AS decimal(19,4)) FROM ARTICULOS WHERE Id = @a", P("@a", id));
        }

        // ---------- Guardado ----------

        [Test]
        public void ActualizarPrecioVenta_CambiaSoloElPrecioYQuedaEnElHistorial()
        {
            ExigirHistorial();
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, 100m, 60m, 5);

            var r = new ArticuloNegocio().ActualizarPrecioVenta(id, 100m, 130.5m);

            Assert.That(r.Estado, Is.EqualTo(EstadoEdicionRapida.Guardado));
            Assert.That(r.ValorActual, Is.EqualTo(130.5m));
            Assert.That(PrecioDe(codigo), Is.EqualTo(130.5m));
            Assert.That(CostoDe(codigo), Is.EqualTo(60m), "el costo no se toca");
            Assert.That(StockDe(codigo), Is.EqualTo(5), "el stock no se toca");
            Assert.That(Escalar<string>("SELECT Nombre FROM ARTICULOS WHERE Id = @a", P("@a", id)), Is.EqualTo("Articulo " + codigo));

            var ultimo = new Negocio_.AjustePreciosNegocio().UltimoAjuste();
            Assert.That(ultimo.TipoAjuste, Is.EqualTo(ArticuloNegocio.TipoAjusteModificacion));
            Assert.That(ultimo.Alcance, Does.Contain(codigo));
            Assert.That(ultimo.CantidadArticulos, Is.EqualTo(1));

            var detalle = new Negocio_.AjustePreciosNegocio().Detalle(ultimo.Id).Rows[0];
            Assert.That(detalle["PrecioAntes"], Is.EqualTo(100m));
            Assert.That(detalle["PrecioDespues"], Is.EqualTo(130.5m));
            Assert.That(detalle["CostoAntes"], Is.EqualTo(60m));
            Assert.That(detalle["CostoDespues"], Is.EqualTo(60m));
        }

        [Test]
        public void ActualizarPrecioCosto_CambiaSoloElCostoYQuedaEnElHistorial()
        {
            ExigirHistorial();
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, 100m, 60m, 5);

            var r = new ArticuloNegocio().ActualizarPrecioCosto(id, 60m, 75.25m);

            Assert.That(r.Estado, Is.EqualTo(EstadoEdicionRapida.Guardado));
            Assert.That(CostoDe(codigo), Is.EqualTo(75.25m));
            Assert.That(PrecioDe(codigo), Is.EqualTo(100m));

            var ultimo = new Negocio_.AjustePreciosNegocio().UltimoAjuste();
            var detalle = new Negocio_.AjustePreciosNegocio().Detalle(ultimo.Id).Rows[0];
            Assert.That(detalle["CostoAntes"], Is.EqualTo(60m));
            Assert.That(detalle["CostoDespues"], Is.EqualTo(75.25m));
            Assert.That(detalle["PrecioAntes"], Is.EqualTo(100m));
            Assert.That(detalle["PrecioDespues"], Is.EqualTo(100m));
        }

        [Test]
        public void ActualizarPrecio_SeGuardaConDosDecimales()
        {
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, 100m, 60m, 5);

            new ArticuloNegocio().ActualizarPrecioVenta(id, 100m, 12.345m);

            Assert.That(Columna("Precio", id), Is.EqualTo(12.35m));
        }

        [Test]
        public void ActualizarStock_CambiaSoloElStockYNoDejaHistorial()
        {
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, 100m, 60m, 5);

            var r = new ArticuloNegocio().ActualizarStock(id, 5, 42);

            Assert.That(r.Estado, Is.EqualTo(EstadoEdicionRapida.Guardado));
            Assert.That(r.ValorActual, Is.EqualTo(42m));
            Assert.That(StockDe(codigo), Is.EqualTo(42));
            Assert.That(PrecioDe(codigo), Is.EqualTo(100m));
            Assert.That(CostoDe(codigo), Is.EqualTo(60m));
            if (HayHistorial())
                Assert.That(AjustesDe(id), Is.EqualTo(0));
        }

        [Test]
        public void ActualizarStock_ACero_SePermite()
        {
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, 100m, 60m, 5);

            Assert.That(new ArticuloNegocio().ActualizarStock(id, 5, 0).Estado, Is.EqualTo(EstadoEdicionRapida.Guardado));
            Assert.That(StockDe(codigo), Is.EqualTo(0));
        }

        [Test]
        public void ElCambioDePrecioHechoEnLaGrillaSePuedeDeshacer()
        {
            ExigirHistorial();
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, 100m, 60m, 5);
            new ArticuloNegocio().ActualizarPrecioVenta(id, 100m, 140m);

            var resultado = new Negocio_.AjustePreciosNegocio().DeshacerUltimo();

            Assert.That(resultado.Revertidos, Is.EqualTo(1));
            Assert.That(PrecioDe(codigo), Is.EqualTo(100m));
        }

        // ---------- Sin cambios / valores que cambiaron en otra pantalla / artículo borrado ----------

        [Test]
        public void MismoValor_NoEscribeNadaNiDejaHistorial()
        {
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, 100m, 60m, 5);

            var negocio = new ArticuloNegocio();
            Assert.That(negocio.ActualizarPrecioVenta(id, 100m, 100m).Estado, Is.EqualTo(EstadoEdicionRapida.SinCambios));
            Assert.That(negocio.ActualizarStock(id, 5, 5).Estado, Is.EqualTo(EstadoEdicionRapida.SinCambios));

            if (HayHistorial())
                Assert.That(AjustesDe(id), Is.EqualTo(0));
        }

        [Test]
        public void StockQueCambioPorUnaVenta_NoSePisa()
        {
            // La grilla mostraba 5; mientras tanto una venta dejó 3. Escribir 20 no puede borrar esa venta del stock.
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, 100m, 60m, 5);
            Ejecutar("UPDATE ARTICULOS SET Stock = 3 WHERE Id = @a", P("@a", id));

            var r = new ArticuloNegocio().ActualizarStock(id, 5, 20);

            Assert.That(r.Estado, Is.EqualTo(EstadoEdicionRapida.CambiadoEnOtraPantalla));
            Assert.That(r.ValorActual, Is.EqualTo(3m));
            Assert.That(StockDe(codigo), Is.EqualTo(3));
        }

        [Test]
        public void PrecioQueCambioEnOtraPantalla_NoSePisaNiDejaHistorial()
        {
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, 100m, 60m, 5);
            Ejecutar("UPDATE ARTICULOS SET Precio = 110 WHERE Id = @a", P("@a", id));

            var r = new ArticuloNegocio().ActualizarPrecioVenta(id, 100m, 150m);

            Assert.That(r.Estado, Is.EqualTo(EstadoEdicionRapida.CambiadoEnOtraPantalla));
            Assert.That(r.ValorActual, Is.EqualTo(110m));
            Assert.That(PrecioDe(codigo), Is.EqualTo(110m));
            if (HayHistorial())
                Assert.That(AjustesDe(id), Is.EqualTo(0));
        }

        [Test]
        public void PrecioViejoConCuatroDecimales_SeComparaComoLoMuestraLaGrilla()
        {
            // La grilla muestra 10,56 para un money 10,5555: no es "cambiado en otra pantalla".
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, 100m, 60m, 5);
            Ejecutar("UPDATE ARTICULOS SET Precio = 10.5555 WHERE Id = @a", P("@a", id));

            var r = new ArticuloNegocio().ActualizarPrecioVenta(id, 10.56m, 12m);

            Assert.That(r.Estado, Is.EqualTo(EstadoEdicionRapida.Guardado));
            Assert.That(PrecioDe(codigo), Is.EqualTo(12m));
        }

        [Test]
        public void ArticuloBorrado_DevuelveNoExiste()
        {
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, 100m, 60m, 5);
            Ejecutar("DELETE FROM ARTICULOS WHERE Id = @a", P("@a", id));

            var negocio = new ArticuloNegocio();
            Assert.That(negocio.ActualizarStock(id, 5, 6).Estado, Is.EqualTo(EstadoEdicionRapida.NoExiste));
            Assert.That(negocio.ActualizarPrecioCosto(id, 60m, 61m).Estado, Is.EqualTo(EstadoEdicionRapida.NoExiste));
        }

        // ---------- Errores de base: rollback ----------

        [Test]
        public void SiFallaElHistorial_ElPrecioNoQuedaCambiado()
        {
            ExigirHistorial();
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, 100m, 60m, 5);
            int ajustesAntes = Escalar<int>("SELECT COUNT(*) FROM AJUSTES_PRECIOS");

            // Falla simulada DESPUÉS del UPDATE del artículo y del encabezado del historial: todo tiene que deshacerse.
            Ejecutar("CREATE TRIGGER " + Trigger + " ON dbo.AJUSTES_PRECIOS_DETALLE AFTER INSERT AS " +
                     "BEGIN IF EXISTS (SELECT 1 FROM inserted WHERE IdArticulo = " + id + ") THROW 50001, 'falla simulada', 1; END");

            Assert.Throws<SqlException>(() => new ArticuloNegocio().ActualizarPrecioVenta(id, 100m, 150m));
            QuitarTrigger();

            Assert.That(PrecioDe(codigo), Is.EqualTo(100m), "el precio no quedó cambiado a medias");
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM AJUSTES_PRECIOS"), Is.EqualTo(ajustesAntes), "no quedó un encabezado huérfano");
            Assert.That(AjustesDe(id), Is.EqualTo(0));
        }

        [Test]
        public void SiFallaElUpdateDelStock_NoQuedaNadaCambiadoYSePuedeVolverAIntentar()
        {
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, 100m, 60m, 5);
            Ejecutar("CREATE TRIGGER " + Trigger + " ON dbo.ARTICULOS AFTER UPDATE AS " +
                     "BEGIN IF EXISTS (SELECT 1 FROM inserted WHERE Id = " + id + ") THROW 50001, 'falla simulada', 1; END");

            var negocio = new ArticuloNegocio();
            Assert.Throws<SqlException>(() => negocio.ActualizarStock(id, 5, 9));
            QuitarTrigger();

            Assert.That(StockDe(codigo), Is.EqualTo(5));

            // La conexión quedó cerrada y sin transacción abierta: el reintento funciona.
            Assert.That(negocio.ActualizarStock(id, 5, 9).Estado, Is.EqualTo(EstadoEdicionRapida.Guardado));
            Assert.That(StockDe(codigo), Is.EqualTo(9));
        }
    }
}
