using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using Negocio_;
using Negocio_.Calculos;
using NUnit.Framework;

namespace POS.Pruebas.Unitarias
{
    // Lista "Productos a modificar" de la pantalla de cambio de precios: lectura de "EXCEPTO CÓDIGOS",
    // el filtro compartido con el UPDATE y los precios estimados.
    [TestFixture]
    [Category("Unitaria")]
    public class VistaPreviaAjusteTests
    {
        // ---------- EXCEPTO CÓDIGOS ----------

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase(",")]
        [TestCase(" , ,, ;  ")]
        public void ParsearCodigos_SinCodigos_DevuelveListaVacia(string texto)
        {
            Assert.That(AlcanceAjuste.ParsearCodigos(texto), Is.Empty);
        }

        [TestCase("123,456", new[] { "123", "456" })]
        [TestCase(" 123 , 456 ", new[] { "123", "456" })]
        [TestCase("123,,456,", new[] { "123", "456" })]
        [TestCase(",123", new[] { "123" })]
        [TestCase("123;456 789", new[] { "123", "456", "789" })]
        [TestCase("123,\t456\r\n789", new[] { "123", "456", "789" })]
        [TestCase("123, 123 ,456,123", new[] { "123", "456" })]
        [TestCase("abc,ABC", new[] { "abc" })]   // SQL Server compara sin distinguir mayúsculas
        [TestCase("7790001234567", new[] { "7790001234567" })]
        public void ParsearCodigos_LimpiaEspaciosVaciosYRepetidos(string texto, string[] esperado)
        {
            Assert.That(AlcanceAjuste.ParsearCodigos(texto), Is.EqualTo(esperado));
        }

        // ---------- Filtro compartido ----------

        private static string Filtro(AlcanceAjuste alcance, out SqlParameterCollection parametros)
        {
            var cmd = new SqlCommand();
            parametros = cmd.Parameters;
            return AjustePreciosNegocio.Filtro(alcance, cmd.Parameters);
        }

        [Test]
        public void Filtro_TodosLosRubrosSinExcepciones_NoFiltraNada()
        {
            string where = Filtro(new AlcanceAjuste { Tipo = "RUBRO", IdSeleccion = 0 }, out var parametros);

            Assert.That(where, Is.EqualTo(""));
            Assert.That(parametros.Count, Is.EqualTo(0));
        }

        [Test]
        public void Filtro_Rubro_FiltraPorCategoriaConParametro()
        {
            string where = Filtro(new AlcanceAjuste { Tipo = "RUBRO", IdSeleccion = 7 }, out var parametros);

            Assert.That(where, Is.EqualTo(" WHERE IdCategoria = @idSel"));
            Assert.That(parametros["@idSel"].Value, Is.EqualTo(7));
        }

        [Test]
        public void Filtro_Marca_FiltraPorMarcaConParametro()
        {
            string where = Filtro(new AlcanceAjuste { Tipo = "MARCA", IdSeleccion = 3 }, out var parametros);

            Assert.That(where, Is.EqualTo(" WHERE IdMarca = @idSel"));
            Assert.That(parametros["@idSel"].Value, Is.EqualTo(3));
        }

        [Test]
        public void Filtro_Codigo_FiltraPorCodigoConParametro()
        {
            string where = Filtro(new AlcanceAjuste { Tipo = "CODIGO", Codigo = "x' OR 1=1 --" }, out var parametros);

            Assert.That(where, Is.EqualTo(" WHERE Codigo = @codigo"));
            Assert.That(parametros["@codigo"].Value, Is.EqualTo("x' OR 1=1 --"));
        }

        [Test]
        public void Filtro_MarcaExcluida_NoDejaAfueraALosArticulosSinMarca()
        {
            string where = Filtro(new AlcanceAjuste { Tipo = "RUBRO", IdSeleccion = 0, IdMarcaExcluida = 5 }, out var parametros);

            Assert.That(where, Is.EqualTo(" WHERE (IdMarca IS NULL OR IdMarca <> @idMarcaEx)"));
            Assert.That(parametros["@idMarcaEx"].Value, Is.EqualTo(5));
        }

        [Test]
        public void Filtro_CodigosExcluidos_VanPorParametroYNoDejanAfueraALosArticulosSinCodigo()
        {
            var alcance = new AlcanceAjuste
            {
                Tipo = "MARCA",
                IdSeleccion = 2,
                CodigosExcluidos = AlcanceAjuste.ParsearCodigos(" 111 ,, 222,'; DROP TABLE ARTICULOS --")
            };

            string where = Filtro(alcance, out var parametros);

            Assert.That(where, Is.EqualTo(" WHERE IdMarca = @idSel AND (Codigo IS NULL OR Codigo NOT IN (@ex0, @ex1, @ex2, @ex3, @ex4, @ex5, @ex6))"));
            Assert.That(parametros["@ex0"].Value, Is.EqualTo("111"));
            Assert.That(parametros["@ex1"].Value, Is.EqualTo("222"));
            Assert.That(parametros["@ex2"].Value, Is.EqualTo("'"));
            Assert.That(parametros["@ex3"].Value, Is.EqualTo("DROP"));
        }

        [Test]
        public void Filtro_SinCodigosExcluidos_NoAgregaCondicion()
        {
            var alcance = new AlcanceAjuste { Tipo = "RUBRO", IdSeleccion = 4, CodigosExcluidos = AlcanceAjuste.ParsearCodigos(" , ") };

            Assert.That(Filtro(alcance, out _), Is.EqualTo(" WHERE IdCategoria = @idSel"));
        }

        [Test]
        public void Filtro_ListaDeCodigosNull_SeTomaComoVacia()
        {
            var alcance = new AlcanceAjuste { Tipo = "MARCA", IdSeleccion = 1, CodigosExcluidos = null };

            Assert.That(Filtro(alcance, out _), Is.EqualTo(" WHERE IdMarca = @idSel"));
        }

        [Test]
        public void Filtro_TodasLasCondicionesSeCombinanConAnd()
        {
            var alcance = new AlcanceAjuste
            {
                Tipo = "RUBRO",
                IdSeleccion = 9,
                IdMarcaExcluida = 2,
                CodigosExcluidos = new List<string> { "A1" }
            };

            Assert.That(Filtro(alcance, out var parametros), Is.EqualTo(
                " WHERE IdCategoria = @idSel AND (IdMarca IS NULL OR IdMarca <> @idMarcaEx) AND (Codigo IS NULL OR Codigo NOT IN (@ex0))"));
            Assert.That(parametros.Count, Is.EqualTo(3));
        }

        [TestCase("PROVEEDOR")]
        [TestCase(null)]
        public void Filtro_AlcanceDesconocido_LanzaArgumentException(string tipo)
        {
            Assert.Throws<ArgumentException>(() => Filtro(new AlcanceAjuste { Tipo = tipo }, out _));
        }

        [Test]
        public void Filtro_SinAlcance_LanzaArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => AjustePreciosNegocio.Filtro(null, new SqlCommand().Parameters));
        }

        // ---------- Precios estimados ----------

        [TestCase(TipoAjustePrecio.PorcentajeCostoYVenta, 10, 66, 110)]
        [TestCase(TipoAjustePrecio.CifraCostoYVenta, 10, 70, 110)]
        [TestCase(TipoAjustePrecio.PorcentajeVenta, 10, 60, 110)]
        [TestCase(TipoAjustePrecio.CifraVenta, 15, 60, 115)]
        [TestCase(TipoAjustePrecio.PorcentajeCosto, 10, 66, 100)]
        [TestCase(TipoAjustePrecio.CifraCosto, 5, 65, 100)]
        public void Calcular_AjustaSoloLoQueIndicaElTipo(TipoAjustePrecio tipo, int valor, int costoEsperado, int precioEsperado)
        {
            PreciosAjustados nuevos = AjusteDePrecios.Calcular(tipo, valor, 60m, 100m);

            Assert.That(nuevos.Costo, Is.EqualTo((decimal)costoEsperado));
            Assert.That(nuevos.Precio, Is.EqualTo((decimal)precioEsperado));
        }

        [Test]
        public void Calcular_RedondeaADosDecimalesComoRoundDeSql()
        {
            // 0,125 * ... : ROUND de SQL Server lleva las mitades lejos del cero (no al par, como Math.Round por defecto).
            Assert.That(AjusteDePrecios.Calcular(TipoAjustePrecio.CifraVenta, 0.005m, 0m, 1.12m).Precio, Is.EqualTo(1.13m));
            Assert.That(AjusteDePrecios.Calcular(TipoAjustePrecio.PorcentajeVenta, 7.5m, 0m, 33.33m).Precio, Is.EqualTo(35.83m));
            Assert.That(AjusteDePrecios.Calcular(TipoAjustePrecio.PorcentajeCosto, -10m, 0.25m, null).Costo, Is.EqualTo(0.23m));
        }

        [Test]
        public void Calcular_VentaSinPrecio_SigueSinPrecio()
        {
            PreciosAjustados nuevos = AjusteDePrecios.Calcular(TipoAjustePrecio.PorcentajeCostoYVenta, 10m, 50m, null);

            Assert.That(nuevos.Precio, Is.Null);
            Assert.That(nuevos.Costo, Is.EqualTo(55m));
        }

        [Test]
        public void Calcular_ConValorNegativo_Baja()
        {
            PreciosAjustados nuevos = AjusteDePrecios.Calcular(TipoAjustePrecio.CifraCostoYVenta, -20m, 60m, 100m);

            Assert.That(nuevos.Costo, Is.EqualTo(40m));
            Assert.That(nuevos.Precio, Is.EqualTo(80m));
        }

        [Test]
        public void Calcular_TipoFueraDeRango_LanzaArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => AjusteDePrecios.Calcular((TipoAjustePrecio)99, 1m, 1m, 1m));
        }

        [Test]
        public void Calcular_CubreLosMismosTiposQueSentenciaUpdate()
        {
            foreach (TipoAjustePrecio tipo in Enum.GetValues(typeof(TipoAjustePrecio)).Cast<TipoAjustePrecio>())
            {
                Assert.DoesNotThrow(() => AjusteDePrecios.SentenciaUpdate(tipo));
                Assert.DoesNotThrow(() => AjusteDePrecios.Calcular(tipo, 1m, 1m, 1m));
            }
        }
    }
}
