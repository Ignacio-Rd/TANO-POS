using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Negocio_;
using Negocio_.Calculos;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // La lista "Productos a modificar" (AjustePreciosNegocio.VistaPrevia) tiene que mostrar EXACTAMENTE los artículos
    // que después cambia Aplicar, con los mismos filtros y excepciones, y los precios estimados tienen que coincidir
    // con los que guarda SQL Server.
    // Limpia a mano lo que crea (como EdicionRapidaArticuloIntegracionTests): Aplicar usa su propia transacción.
    [TestFixture]
    [NUnit.Framework.Category("Integracion")]
    public class VistaPreviaAjusteIntegracionTests : BaseConexion
    {
        private readonly List<int> _articulos = new List<int>();
        private readonly List<int> _ajustes = new List<int>();
        private int _rubro, _otroRubro, _marca, _marcaExcluida;

        // Artículos del rubro de prueba (salvo F).
        private int _a, _b, _c, _d, _e, _f;
        private string _codA, _codB, _codC, _codE, _codF;

        [SetUp]
        public void Preparar()
        {
            _articulos.Clear();
            _ajustes.Clear();
            string sufijo = Guid.NewGuid().ToString("N").Substring(0, 8);
            _rubro = Insertar("INSERT INTO CATEGORIAS (Descripcion) VALUES (@d)", P("@d", "Rubro VP " + sufijo));
            _otroRubro = Insertar("INSERT INTO CATEGORIAS (Descripcion) VALUES (@d)", P("@d", "Otro rubro VP " + sufijo));
            _marca = Insertar("INSERT INTO MARCAS (Descripcion) VALUES (@d)", P("@d", "Marca VP " + sufijo));
            _marcaExcluida = Insertar("INSERT INTO MARCAS (Descripcion) VALUES (@d)", P("@d", "Marca excluida VP " + sufijo));

            _codA = CodigoUnico(); _codB = CodigoUnico(); _codC = CodigoUnico(); _codE = CodigoUnico(); _codF = CodigoUnico();
            _a = Nuevo(_codA, "VP A", 100m, 60m, _marca, _rubro);
            _b = Nuevo(_codB, "VP B", 33.33m, 20.05m, _marcaExcluida, _rubro);
            _c = Nuevo(_codC, "VP C sin marca", 10.10m, 5.55m, null, _rubro);
            _d = Nuevo(null, "VP D sin codigo", 99.99m, 45.45m, _marca, _rubro);
            _e = Nuevo(_codE, "VP E", 12.5m, 7.25m, _marca, _rubro);
            _f = Nuevo(_codF, "VP F otro rubro", 50m, 30m, _marca, _otroRubro);
        }

        [TearDown]
        public void Limpiar()
        {
            foreach (int id in _ajustes)
                Ejecutar("DELETE FROM AJUSTES_PRECIOS_DETALLE WHERE IdAjuste = @a; DELETE FROM AJUSTES_PRECIOS WHERE Id = @a", P("@a", id));
            foreach (int id in _articulos)
                Ejecutar("DELETE FROM ARTICULOS WHERE Id = @a", P("@a", id));
            Ejecutar("DELETE FROM MARCAS WHERE Id IN (@m1, @m2)", P("@m1", _marca), P("@m2", _marcaExcluida));
            Ejecutar("DELETE FROM CATEGORIAS WHERE Id IN (@c1, @c2)", P("@c1", _rubro), P("@c2", _otroRubro));
        }

        private int Nuevo(string codigo, string nombre, decimal precio, decimal costo, int? marca, int rubro)
        {
            int id = CrearArticulo(codigo, nombre, precio, costo, 3, marca, rubro);
            _articulos.Add(id);
            return id;
        }

        private static void ExigirHistorial()
        {
            bool hay = Escalar<int>("SELECT CASE WHEN OBJECT_ID('dbo.AJUSTES_PRECIOS','U') IS NOT NULL AND OBJECT_ID('dbo.AJUSTES_PRECIOS_DETALLE','U') IS NOT NULL THEN 1 ELSE 0 END") == 1;
            if (!hay)
                Assert.Ignore("Esta base de pruebas no tiene las tablas AJUSTES_PRECIOS (se crean con BaseDeDatos/CATALOGO_DB_RECUPERADA.sql).");
        }

        private static List<int> Ids(IEnumerable<FilaVistaPrevia> filas)
        {
            return filas.Select(f => f.Id).OrderBy(i => i).ToList();
        }

        private static List<int> Esperados(params int[] ids)
        {
            return ids.OrderBy(i => i).ToList();
        }

        private AlcanceAjuste Alcance(string caso)
        {
            switch (caso)
            {
                case "RubroConExcepciones":
                    return new AlcanceAjuste
                    {
                        Tipo = "RUBRO", IdSeleccion = _rubro, Descripcion = "prueba",
                        IdMarcaExcluida = _marcaExcluida, MarcaExcluidaNombre = "excluida",
                        CodigosExcluidos = AlcanceAjuste.ParsearCodigos("  " + _codE + " ,, ,")
                    };
                case "Rubro":
                    return new AlcanceAjuste { Tipo = "RUBRO", IdSeleccion = _rubro, Descripcion = "prueba" };
                case "MarcaConCodigos":
                    return new AlcanceAjuste
                    {
                        Tipo = "MARCA", IdSeleccion = _marca, Descripcion = "prueba",
                        CodigosExcluidos = AlcanceAjuste.ParsearCodigos(_codA + "; " + _codF + ",")
                    };
                case "Codigo":
                    return new AlcanceAjuste { Tipo = "CODIGO", Codigo = _codB, Descripcion = "prueba" };
                // Quitados a mano con la X (por Id): D no tiene código, igual se puede quitar.
                case "RubroConQuitados":
                    return new AlcanceAjuste
                    {
                        Tipo = "RUBRO", IdSeleccion = _rubro, Descripcion = "prueba",
                        IdsExcluidos = new HashSet<int> { _a, _d }, ExcluidosDescripcion = new List<string> { _codA, "VP D sin codigo" }
                    };
                case "RubroConExcepcionesYQuitados":
                    var alcance = Alcance("RubroConExcepciones");
                    alcance.IdsExcluidos = new HashSet<int> { _c };
                    return alcance;
                case "MarcaConCodigosYQuitados":
                    var deMarca = Alcance("MarcaConCodigos");
                    deMarca.IdsExcluidos = new HashSet<int> { _e };
                    return deMarca;
                case "TodosLosRubrosConQuitados":
                    return new AlcanceAjuste { Tipo = "RUBRO", IdSeleccion = 0, Descripcion = "prueba", IdsExcluidos = new HashSet<int> { _b, _f } };
                default:
                    throw new ArgumentException(caso);
            }
        }

        // ---------- Qué muestra la lista ----------

        [Test]
        public void VistaPrevia_Rubro_TraeTodoElRubroYNadaDeOtro()
        {
            var filas = new AjustePreciosNegocio().VistaPrevia(Alcance("Rubro"));

            Assert.That(Ids(filas), Is.EqualTo(Esperados(_a, _b, _c, _d, _e)));
        }

        [Test]
        public void VistaPrevia_RubroConExcepciones_SacaLaMarcaYLosCodigosPeroNoLosQueNoTienenMarcaOCodigo()
        {
            var filas = new AjustePreciosNegocio().VistaPrevia(Alcance("RubroConExcepciones"));

            // B es de la marca exceptuada y E está en "EXCEPTO CÓDIGOS"; C (sin marca) y D (sin código) siguen.
            Assert.That(Ids(filas), Is.EqualTo(Esperados(_a, _c, _d)));
        }

        [Test]
        public void VistaPrevia_MarcaConCodigosExcluidos()
        {
            var filas = new AjustePreciosNegocio().VistaPrevia(Alcance("MarcaConCodigos"));

            Assert.That(Ids(filas), Is.EqualTo(Esperados(_d, _e)));
        }

        [Test]
        public void VistaPrevia_Codigo_TraeSoloEseProductoConSusDatos()
        {
            var fila = new AjustePreciosNegocio().VistaPrevia(Alcance("Codigo")).Single();

            Assert.That(fila.Id, Is.EqualTo(_b));
            Assert.That(fila.Codigo, Is.EqualTo(_codB));
            Assert.That(fila.Nombre, Is.EqualTo("VP B"));
            Assert.That(fila.Stock, Is.EqualTo(3));
            Assert.That(fila.PrecioCosto, Is.EqualTo(20.05m));
            Assert.That(fila.Precio, Is.EqualTo(33.33m));
        }

        [Test]
        public void VistaPrevia_CodigoInexistente_NoTraeNada()
        {
            var alcance = new AlcanceAjuste { Tipo = "CODIGO", Codigo = CodigoUnico() };

            Assert.That(new AjustePreciosNegocio().VistaPrevia(alcance), Is.Empty);
        }

        [Test]
        public void VistaPrevia_CodigosExcluidosConEspaciosYComasDeMas_SeIgnoranLosVacios()
        {
            var alcance = Alcance("Rubro");
            alcance.CodigosExcluidos = AlcanceAjuste.ParsearCodigos(" ,  " + _codA + "  ,,, " + _codC + " ,");

            Assert.That(Ids(new AjustePreciosNegocio().VistaPrevia(alcance)), Is.EqualTo(Esperados(_b, _d, _e)));
        }

        [Test]
        public void VistaPrevia_TodosLosRubros_IncluyeLosDeCualquierRubroMenosLosExceptuados()
        {
            var alcance = new AlcanceAjuste
            {
                Tipo = "RUBRO", IdSeleccion = 0,
                IdMarcaExcluida = _marcaExcluida,
                CodigosExcluidos = AlcanceAjuste.ParsearCodigos(_codA + "," + _codF)
            };

            List<int> ids = Ids(new AjustePreciosNegocio().VistaPrevia(alcance));

            Assert.That(ids, Does.Contain(_c).And.Contains(_d).And.Contains(_e));
            Assert.That(ids, Does.Not.Contain(_a).And.Not.Contains(_b).And.Not.Contains(_f));
        }

        [Test]
        public void VistaPrevia_UsaParametros_UnCodigoConComillasNoRompeLaConsulta()
        {
            var alcance = Alcance("Rubro");
            alcance.CodigosExcluidos = new List<string> { "x' OR '1'='1", "--" };

            Assert.That(Ids(new AjustePreciosNegocio().VistaPrevia(alcance)), Is.EqualTo(Esperados(_a, _b, _c, _d, _e)));
        }

        // ---------- Lo que se ve es lo que se cambia ----------

        [TestCase("Rubro", "PORC_COSTOVENTA", "7.5")]
        [TestCase("RubroConExcepciones", "PORC_VENTA", "12.345")]
        [TestCase("MarcaConCodigos", "CIFRA_COSTOVENTA", "0.005")]
        [TestCase("Codigo", "PORC_COSTO", "-10")]
        [TestCase("RubroConQuitados", "PORC_COSTOVENTA", "10")]
        [TestCase("RubroConExcepcionesYQuitados", "CIFRA_VENTA", "3")]
        [TestCase("MarcaConCodigosYQuitados", "PORC_VENTA", "5")]
        public void Aplicar_ModificaExactamenteLoQueMostroLaVistaPreviaYConLosPreciosEstimados(string caso, string tipo, string valorTexto)
        {
            ExigirHistorial();
            decimal valor = decimal.Parse(valorTexto, System.Globalization.CultureInfo.InvariantCulture);
            var negocio = new AjustePreciosNegocio();
            AlcanceAjuste alcance = Alcance(caso);

            List<FilaVistaPrevia> previa = negocio.VistaPrevia(alcance);
            int idAjuste = negocio.Aplicar(alcance, valor, tipo);
            _ajustes.Add(idAjuste);

            Assert.That(idAjuste, Is.GreaterThan(0));
            DataTable detalle = Detalle(idAjuste);
            Assert.That(detalle.Rows.Cast<DataRow>().Select(r => (int)r["IdArticulo"]).OrderBy(i => i).ToList(),
                        Is.EqualTo(Ids(previa)), "Aplicar tocó artículos distintos de los que mostró la lista");

            TipoAjustePrecio tipoEnum = AjusteDePrecios.Parsear(tipo);
            foreach (FilaVistaPrevia fila in previa)
            {
                PreciosAjustados estimado = AjusteDePrecios.Calcular(tipoEnum, valor, fila.PrecioCosto, fila.Precio);
                Assert.That(Escalar<decimal>("SELECT PrecioCosto FROM ARTICULOS WHERE Id = @a", P("@a", fila.Id)),
                            Is.EqualTo(estimado.Costo), "Costo estimado de " + fila.Nombre);
                Assert.That(Escalar<decimal>("SELECT Precio FROM ARTICULOS WHERE Id = @a", P("@a", fila.Id)),
                            Is.EqualTo(estimado.Precio), "Venta estimada de " + fila.Nombre);
            }
        }

        // ---------- Quitados a mano con la X ----------

        [Test]
        public void VistaPrevia_RubroConQuitados_NoTraeLosQuitadosAunqueNoTenganCodigo()
        {
            Assert.That(Ids(new AjustePreciosNegocio().VistaPrevia(Alcance("RubroConQuitados"))), Is.EqualTo(Esperados(_b, _c, _e)));
        }

        [Test]
        public void VistaPrevia_MarcaConCodigosYQuitados_CombinaAmbasExcepciones()
        {
            // "EXCEPTO CÓDIGOS" saca A y F; la X saca E: queda D.
            Assert.That(Ids(new AjustePreciosNegocio().VistaPrevia(Alcance("MarcaConCodigosYQuitados"))), Is.EqualTo(Esperados(_d)));
        }

        [Test]
        public void VistaPrevia_TodosLosRubrosConQuitados_SacaSoloEsos()
        {
            List<int> ids = Ids(new AjustePreciosNegocio().VistaPrevia(Alcance("TodosLosRubrosConQuitados")));

            Assert.That(ids, Does.Contain(_a).And.Contains(_c).And.Contains(_d).And.Contains(_e));
            Assert.That(ids, Does.Not.Contain(_b).And.Not.Contains(_f));
        }

        [Test]
        public void Aplicar_RubroConQuitados_NoTocaLosQuitadosYLoDejaEnElInforme()
        {
            ExigirHistorial();
            var negocio = new AjustePreciosNegocio();

            int idAjuste = negocio.Aplicar(Alcance("RubroConQuitados"), 10m, "PORC_COSTOVENTA");
            _ajustes.Add(idAjuste);

            Assert.That(Escalar<decimal>("SELECT Precio FROM ARTICULOS WHERE Id = @a", P("@a", _a)), Is.EqualTo(100m), "A se quitó: no cambia");
            Assert.That(Escalar<decimal>("SELECT Precio FROM ARTICULOS WHERE Id = @a", P("@a", _d)), Is.EqualTo(99.99m), "D se quitó: no cambia");
            Assert.That(Escalar<decimal>("SELECT Precio FROM ARTICULOS WHERE Id = @a", P("@a", _e)), Is.EqualTo(13.75m));
            Assert.That(negocio.UltimoAjuste().Excepciones, Is.EqualTo("Quitados de la lista (2): " + _codA + ", VP D sin codigo"));
        }

        [Test]
        public void Aplicar_CodigoConElProductoQuitado_NoCambiaNada()
        {
            ExigirHistorial();
            var alcance = Alcance("Codigo");
            alcance.IdsExcluidos = new HashSet<int> { _b };

            Assert.That(new AjustePreciosNegocio().VistaPrevia(alcance), Is.Empty);
            Assert.That(new AjustePreciosNegocio().Aplicar(alcance, 10m, "PORC_VENTA"), Is.EqualTo(0));
            Assert.That(Escalar<decimal>("SELECT Precio FROM ARTICULOS WHERE Id = @a", P("@a", _b)), Is.EqualTo(33.33m));
        }

        [Test]
        public void Aplicar_DespuesLaVistaPreviaMuestraLosPreciosNuevos()
        {
            ExigirHistorial();
            var negocio = new AjustePreciosNegocio();

            _ajustes.Add(negocio.Aplicar(Alcance("Codigo"), 10m, "CIFRA_VENTA"));

            FilaVistaPrevia fila = negocio.VistaPrevia(Alcance("Codigo")).Single();
            Assert.That(fila.Precio, Is.EqualTo(43.33m));
            Assert.That(fila.PrecioCosto, Is.EqualTo(20.05m));
        }

        [Test]
        public void Aplicar_CodigoInexistente_NoCambiaNadaIgualQueLaVistaPreviaVacia()
        {
            ExigirHistorial();
            var alcance = new AlcanceAjuste { Tipo = "CODIGO", Codigo = CodigoUnico(), Descripcion = "prueba" };

            Assert.That(new AjustePreciosNegocio().VistaPrevia(alcance), Is.Empty);
            Assert.That(new AjustePreciosNegocio().Aplicar(alcance, 10m, "PORC_VENTA"), Is.EqualTo(0));
        }

        private static DataTable Detalle(int idAjuste)
        {
            var tabla = new DataTable();
            using (var cn = new System.Data.SqlClient.SqlConnection(Cadena))
            using (var da = new System.Data.SqlClient.SqlDataAdapter("SELECT IdArticulo FROM AJUSTES_PRECIOS_DETALLE WHERE IdAjuste = @id", cn))
            {
                da.SelectCommand.Parameters.AddWithValue("@id", idAjuste);
                da.Fill(tabla);
            }
            return tabla;
        }
    }
}
