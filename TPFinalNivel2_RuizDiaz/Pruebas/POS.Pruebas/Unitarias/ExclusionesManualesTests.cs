using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using Negocio_;
using NUnit.Framework;

namespace POS.Pruebas.Unitarias
{
    // La X de la lista "Productos a modificar": quitar, deshacer (pila), limpiar al cambiar el filtro, y lo que
    // recibe el WHERE compartido por VistaPrevia y Aplicar. Sin base.
    [TestFixture]
    [Category("Unitaria")]
    public class ExclusionesManualesTests
    {
        private static FilaVistaPrevia Fila(int id, string codigo = null, string nombre = null)
        {
            return new FilaVistaPrevia { Id = id, Codigo = codigo ?? "C" + id, Nombre = nombre ?? "Art " + id, PrecioCosto = 10m, Precio = 20m };
        }

        private static List<FilaVistaPrevia> Lista(params int[] ids)
        {
            return ids.Select(i => Fila(i)).ToList();
        }

        private static List<int> Ids(IEnumerable<FilaVistaPrevia> filas)
        {
            return filas.Select(f => f.Id).ToList();
        }

        private static AlcanceAjuste Marca(int id, string codigos = null)
        {
            return new AlcanceAjuste { Tipo = "MARCA", IdSeleccion = id, CodigosExcluidos = AlcanceAjuste.ParsearCodigos(codigos) };
        }

        private static AlcanceAjuste Rubro(int id, int marcaExcluida = 0, string codigos = null)
        {
            return new AlcanceAjuste { Tipo = "RUBRO", IdSeleccion = id, IdMarcaExcluida = marcaExcluida, CodigosExcluidos = AlcanceAjuste.ParsearCodigos(codigos) };
        }

        private static AlcanceAjuste Producto(string codigo)
        {
            return new AlcanceAjuste { Tipo = "CODIGO", Codigo = codigo };
        }

        // Exclusiones con un filtro ya fijado (como cuando la pantalla cargó la lista).
        private static ExclusionesManuales Con(AlcanceAjuste alcance)
        {
            var ex = new ExclusionesManuales();
            ex.SincronizarFiltro(alcance);
            return ex;
        }

        // ---------- Quitar ----------

        [Test]
        public void Quitar_SacaLaFilaDeLaListaYMantieneElOrden()
        {
            var ex = Con(Marca(3));

            Assert.That(ex.Quitar(Fila(2)), Is.True);

            Assert.That(Ids(ex.Visibles(Lista(1, 2, 3, 4))), Is.EqualTo(new[] { 1, 3, 4 }));
            Assert.That(ex.Cantidad, Is.EqualTo(1));
            Assert.That(ex.Contiene(2), Is.True);
            Assert.That(ex.PuedeDeshacer, Is.True);
        }

        [Test]
        public void Quitar_DosVecesLaMismaFila_NoSeApilaDosVeces()
        {
            var ex = Con(Marca(3));
            ex.Quitar(Fila(2));

            Assert.That(ex.Quitar(Fila(2)), Is.False);
            Assert.That(ex.Cantidad, Is.EqualTo(1));
            Assert.That(ex.Deshacer().Id, Is.EqualTo(2));
            Assert.That(ex.PuedeDeshacer, Is.False, "no tiene que quedar un segundo 'deshacer' del mismo producto");
        }

        [Test]
        public void Quitar_Null_NoHaceNada()
        {
            var ex = new ExclusionesManuales();

            Assert.That(ex.Quitar(null), Is.False);
            Assert.That(ex.Cantidad, Is.EqualTo(0));
        }

        [Test]
        public void Quitar_UnArticuloSinCodigo_SeQuitaPorId()
        {
            var ex = Con(Rubro(1));
            var sinCodigo = new FilaVistaPrevia { Id = 7, Codigo = "", Nombre = "Suelto" };
            var otroSinCodigo = new FilaVistaPrevia { Id = 8, Codigo = "", Nombre = "Otro suelto" };

            ex.Quitar(sinCodigo);

            Assert.That(Ids(ex.Visibles(new[] { sinCodigo, otroSinCodigo })), Is.EqualTo(new[] { 8 }));
        }

        [Test]
        public void Visibles_SinFilasONull_DevuelveListaVacia()
        {
            Assert.That(new ExclusionesManuales().Visibles(null), Is.Empty);
        }

        // ---------- Deshacer (pila) ----------

        [Test]
        public void Deshacer_DevuelveElUltimoQuitadoPrimero()
        {
            var ex = Con(Rubro(0));
            ex.Quitar(Fila(1));
            ex.Quitar(Fila(3));
            ex.Quitar(Fila(2));

            Assert.That(ex.Deshacer().Id, Is.EqualTo(2));
            Assert.That(Ids(ex.Visibles(Lista(1, 2, 3, 4))), Is.EqualTo(new[] { 2, 4 }), "vuelve a su lugar de siempre");
            Assert.That(ex.Deshacer().Id, Is.EqualTo(3));
            Assert.That(ex.Deshacer().Id, Is.EqualTo(1));
            Assert.That(Ids(ex.Visibles(Lista(1, 2, 3, 4))), Is.EqualTo(new[] { 1, 2, 3, 4 }));
        }

        [Test]
        public void Deshacer_ConLaPilaVacia_DevuelveNullYNoSePuedeDeshacer()
        {
            var ex = Con(Marca(1));

            Assert.That(ex.PuedeDeshacer, Is.False);
            Assert.That(ex.Deshacer(), Is.Null);

            ex.Quitar(Fila(5));
            ex.Deshacer();
            Assert.That(ex.PuedeDeshacer, Is.False);
            Assert.That(ex.Deshacer(), Is.Null);
        }

        // ---------- Limpiar al cambiar el filtro ----------

        [Test]
        public void Marca_CambiarDeMarca_LimpiaLosQuitadosYElDeshacer()
        {
            var ex = Con(Marca(1));
            ex.Quitar(Fila(10));

            Assert.That(ex.SincronizarFiltro(Marca(2)), Is.True);

            Assert.That(ex.Cantidad, Is.EqualTo(0));
            Assert.That(ex.PuedeDeshacer, Is.False);
        }

        [Test]
        public void Marca_CambiarLosCodigosExceptuados_Limpia()
        {
            var ex = Con(Marca(1, "111"));
            ex.Quitar(Fila(10));

            Assert.That(ex.SincronizarFiltro(Marca(1, "111, 222")), Is.True);
            Assert.That(ex.Cantidad, Is.EqualTo(0));
        }

        [Test]
        public void Marca_MismoFiltro_NoLimpia()
        {
            var ex = Con(Marca(1, "111,222"));
            ex.Quitar(Fila(10));

            // Al volver a cargar la lista (o al aplicar) con los mismos filtros, los quitados siguen.
            Assert.That(ex.SincronizarFiltro(Marca(1, "111,222")), Is.False);
            Assert.That(ex.Contiene(10), Is.True);
        }

        [TestCase("111,222", " 111 ,, 222 ,")]
        [TestCase("111,222", "222;111")]
        [TestCase("abc", "ABC")]
        public void CodigosEscritosDistintoPeroMismaLista_NoLimpia(string antes, string despues)
        {
            var ex = Con(Marca(1, antes));
            ex.Quitar(Fila(10));

            Assert.That(ex.SincronizarFiltro(Marca(1, despues)), Is.False, "un espacio o una coma de más no cambia la lista");
            Assert.That(ex.Cantidad, Is.EqualTo(1));
        }

        [Test]
        public void Categoria_CambiarDeRubro_Limpia()
        {
            var ex = Con(Rubro(4));
            ex.Quitar(Fila(10));
            ex.Quitar(Fila(11));

            Assert.That(ex.SincronizarFiltro(Rubro(5)), Is.True);
            Assert.That(ex.Cantidad, Is.EqualTo(0));
            Assert.That(ex.PuedeDeshacer, Is.False);
        }

        [Test]
        public void Categoria_PasarATodosLosRubros_Limpia()
        {
            var ex = Con(Rubro(4));
            ex.Quitar(Fila(10));

            Assert.That(ex.SincronizarFiltro(Rubro(0)), Is.True);
            Assert.That(ex.Cantidad, Is.EqualTo(0));
        }

        [Test]
        public void Categoria_CambiarLaMarcaExceptuada_Limpia()
        {
            var ex = Con(Rubro(4, marcaExcluida: 0));
            ex.Quitar(Fila(10));

            Assert.That(ex.SincronizarFiltro(Rubro(4, marcaExcluida: 9)), Is.True);
            Assert.That(ex.Cantidad, Is.EqualTo(0));
        }

        [Test]
        public void Categoria_CambiarLosCodigosExceptuados_Limpia()
        {
            var ex = Con(Rubro(4, 9, "A1"));
            ex.Quitar(Fila(10));

            Assert.That(ex.SincronizarFiltro(Rubro(4, 9, "")), Is.True);
            Assert.That(ex.Cantidad, Is.EqualTo(0));
        }

        [Test]
        public void Categoria_VolverAlMismoRubroDespuesDeCambiar_NoRecuperaLosQuitados()
        {
            var ex = Con(Rubro(4));
            ex.Quitar(Fila(10));
            ex.SincronizarFiltro(Rubro(5));

            Assert.That(ex.SincronizarFiltro(Rubro(4)), Is.False, "ya no había nada para limpiar");
            Assert.That(ex.Contiene(10), Is.False);
        }

        [Test]
        public void Producto_CambiarElCodigo_Limpia()
        {
            var ex = Con(Producto("779001"));
            ex.Quitar(Fila(10));

            Assert.That(ex.SincronizarFiltro(Producto("779002")), Is.True);
            Assert.That(ex.Cantidad, Is.EqualTo(0));
        }

        [Test]
        public void SinFiltroElegido_Limpia()
        {
            var ex = Con(Marca(1));
            ex.Quitar(Fila(10));

            Assert.That(ex.SincronizarFiltro(null), Is.True);
            Assert.That(ex.Cantidad, Is.EqualTo(0));
        }

        [Test]
        public void CambiarDeModo_ConElMismoId_Limpia()
        {
            Assert.That(ExclusionesManuales.ClaveFiltro(Marca(3)), Is.Not.EqualTo(ExclusionesManuales.ClaveFiltro(Rubro(3))));
        }

        [Test]
        public void Limpiar_VaciaQuitadosYPila()
        {
            var ex = Con(Marca(1));
            ex.Quitar(Fila(10));

            ex.Limpiar();

            Assert.That(ex.Cantidad, Is.EqualTo(0));
            Assert.That(ex.PuedeDeshacer, Is.False);
        }

        // ---------- Lo que recibe Aplicar ----------

        [Test]
        public void AplicarA_PasaLosIdsYLaDescripcionParaElInformeSinTocarLosCodigosDelUsuario()
        {
            var ex = Con(Rubro(1, 0, "999"));
            ex.Quitar(Fila(5, "777"));
            ex.Quitar(Fila(6, "", "Pan suelto"));
            var alcance = Rubro(1, 0, "999");

            ex.AplicarA(alcance);

            Assert.That(alcance.IdsExcluidos, Is.EquivalentTo(new[] { 5, 6 }));
            Assert.That(alcance.ExcluidosDescripcion, Is.EqualTo(new[] { "777", "Pan suelto" }));
            Assert.That(alcance.CodigosExcluidos, Is.EqualTo(new[] { "999" }), "el EXCEPTO CÓDIGOS del usuario no cambia");
        }

        [Test]
        public void AplicarA_EsUnaCopia_DeshacerDespuesNoCambiaElAlcance()
        {
            var ex = Con(Marca(1));
            ex.Quitar(Fila(5));
            var alcance = Marca(1);
            ex.AplicarA(alcance);

            ex.Deshacer();

            Assert.That(alcance.IdsExcluidos, Is.EquivalentTo(new[] { 5 }));
        }

        [Test]
        public void AplicarA_SinAlcance_LanzaArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new ExclusionesManuales().AplicarA(null));
        }

        // ---------- El WHERE compartido ----------

        private static string Filtro(AlcanceAjuste alcance, out SqlParameterCollection parametros)
        {
            var cmd = new SqlCommand();
            parametros = cmd.Parameters;
            return AjustePreciosNegocio.Filtro(alcance, cmd.Parameters);
        }

        [Test]
        public void Filtro_Marca_ConQuitadosAMano_LosSacaPorIdConParametros()
        {
            var alcance = Marca(3, "A1");
            alcance.IdsExcluidos = new HashSet<int> { 42, 7 };

            string where = Filtro(alcance, out var parametros);

            Assert.That(where, Is.EqualTo(" WHERE IdMarca = @idSel AND (Codigo IS NULL OR Codigo NOT IN (@ex0)) AND Id NOT IN (@idEx0, @idEx1)"));
            Assert.That(parametros["@idEx0"].Value, Is.EqualTo(7));
            Assert.That(parametros["@idEx1"].Value, Is.EqualTo(42));
        }

        [Test]
        public void Filtro_Categoria_TodosLosRubrosConQuitados_SoloFiltraEsos()
        {
            var alcance = Rubro(0);
            alcance.IdsExcluidos = new HashSet<int> { 1 };

            Assert.That(Filtro(alcance, out _), Is.EqualTo(" WHERE Id NOT IN (@idEx0)"));
        }

        [Test]
        public void Filtro_Producto_ConQuitados_TambienLosSaca()
        {
            var alcance = Producto("779");
            alcance.IdsExcluidos = new HashSet<int> { 8 };

            Assert.That(Filtro(alcance, out _), Is.EqualTo(" WHERE Codigo = @codigo AND Id NOT IN (@idEx0)"));
        }

        [Test]
        public void Filtro_SinQuitadosONull_NoAgregaCondicion()
        {
            var alcance = Marca(3);
            Assert.That(Filtro(alcance, out _), Is.EqualTo(" WHERE IdMarca = @idSel"));

            alcance.IdsExcluidos = null;
            Assert.That(Filtro(alcance, out _), Is.EqualTo(" WHERE IdMarca = @idSel"));
        }

        [Test]
        public void Filtro_DemasiadosQuitados_AvisaEnVezDePasarseDelLimiteDeSqlServer()
        {
            var alcance = Marca(3);
            alcance.IdsExcluidos = new HashSet<int>(Enumerable.Range(1, AlcanceAjuste.MaximoExcluidosManuales + 1));

            Assert.Throws<InvalidOperationException>(() => Filtro(alcance, out _));
        }

        // ---------- Informe ----------

        [Test]
        public void TextoExcepciones_IncluyeLosQuitadosYNoPasaDe500Caracteres()
        {
            var alcance = Rubro(1, 0, "999");
            alcance.IdsExcluidos = new HashSet<int>(Enumerable.Range(1, 300));
            alcance.ExcluidosDescripcion = Enumerable.Range(1, 300).Select(i => "COD" + i).ToList();

            string texto = AjustePreciosNegocio.TextoExcepciones(alcance);

            Assert.That(texto, Does.StartWith("Códigos: 999 | Quitados de la lista (300): COD1, COD2"));
            Assert.That(texto.Length, Is.EqualTo(500));
            Assert.That(texto, Does.EndWith("…"));
        }

        [Test]
        public void TextoExcepciones_SinExcepciones_EsNull()
        {
            Assert.That(AjustePreciosNegocio.TextoExcepciones(Marca(1)), Is.Null);
        }
    }
}
