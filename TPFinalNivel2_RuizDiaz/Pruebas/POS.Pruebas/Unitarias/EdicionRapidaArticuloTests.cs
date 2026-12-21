using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Dominio;
using Negocios;
using NUnit.Framework;
using TPFinalNivel2_RuizDiaz;
using TPFinalNivel2_RuizDiaz.Infraestructura;

namespace POS.Pruebas.Unitarias
{
    // Edición directa de Precio Costo, Precio Venta y Stock en la grilla de Artículos.
    // Estas pruebas no usan la base: lo inválido o lo que no cambió se resuelve antes de llegar al SQL.
    [TestFixture]
    [NUnit.Framework.Category("Unitaria")]
    [SetCulture("es-AR")]
    public class EdicionRapidaArticuloTests
    {
        // ---------- Qué columnas se editan ----------

        [TestCase("PrecioCosto", CampoEdicionRapida.PrecioCosto)]
        [TestCase("Precio", CampoEdicionRapida.PrecioVenta)]
        [TestCase("Stock", CampoEdicionRapida.Stock)]
        public void LasTresColumnasEditables(string propiedad, CampoEdicionRapida esperado)
        {
            CampoEdicionRapida campo;
            Assert.That(EdicionRapidaArticulo.TryCampoDeColumna(propiedad, out campo), Is.True);
            Assert.That(campo, Is.EqualTo(esperado));
        }

        [TestCase("codigo")]
        [TestCase("Nombre")]
        [TestCase("Descripcion")]
        [TestCase("Marca")]
        [TestCase("Categoria")]
        [TestCase("Id")]
        [TestCase("URL")]
        [TestCase("")]
        [TestCase(null)]
        public void ElRestoEsDeSoloLectura(string propiedad)
        {
            CampoEdicionRapida campo;
            Assert.That(EdicionRapidaArticulo.TryCampoDeColumna(propiedad, out campo), Is.False);
        }

        [Test]
        public void ValorDeYAsignar_TocanSoloElCampoPedido()
        {
            var a = new Articulos { PrecioCosto = 1m, Precio = 2m, Stock = 3 };

            EdicionRapidaArticulo.Asignar(a, CampoEdicionRapida.PrecioVenta, 20m);
            EdicionRapidaArticulo.Asignar(a, CampoEdicionRapida.Stock, 30m);

            Assert.That(a.PrecioCosto, Is.EqualTo(1m));
            Assert.That(a.Precio, Is.EqualTo(20m));
            Assert.That(a.Stock, Is.EqualTo(30));
            Assert.That(EdicionRapidaArticulo.ValorDe(a, CampoEdicionRapida.Stock), Is.EqualTo(30m));
        }

        // ---------- Doble Enter ----------

        [Test]
        public void Enter_EnCeldaEditableSinEditar_EntraAEditar()
        {
            Assert.That(EdicionRapidaArticulo.DecidirEnter(enEdicion: false, celdaEditable: true, esRepeticion: false),
                        Is.EqualTo(AccionEnter.EmpezarEdicion));
        }

        [Test]
        public void Enter_Editando_ConfirmaYGuarda()
        {
            Assert.That(EdicionRapidaArticulo.DecidirEnter(enEdicion: true, celdaEditable: true, esRepeticion: false),
                        Is.EqualTo(AccionEnter.ConfirmarEdicion));
        }

        [Test]
        public void Enter_EnColumnaDeSoloLectura_HaceLoDeSiempre()
        {
            Assert.That(EdicionRapidaArticulo.DecidirEnter(enEdicion: false, celdaEditable: false, esRepeticion: false),
                        Is.EqualTo(AccionEnter.Normal));
            Assert.That(EdicionRapidaArticulo.DecidirEnter(enEdicion: false, celdaEditable: false, esRepeticion: true),
                        Is.EqualTo(AccionEnter.Normal));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Enter_ConLaTeclaApretada_NoReabreNiVuelveAGuardar(bool enEdicion)
        {
            // Después de guardar, la autorepetición del mismo Enter no tiene que abrir otra edición enseguida.
            Assert.That(EdicionRapidaArticulo.DecidirEnter(enEdicion, celdaEditable: true, esRepeticion: true),
                        Is.EqualTo(AccionEnter.Ignorar));
        }

        // ---------- Precios ----------

        [TestCase("1500", 1500)]
        [TestCase("1500,50", 1500.5)]
        [TestCase("1500.50", 1500.5)]          // con la cultura de Windows en español esto se leía 150050
        [TestCase("3.900,00", 3900)]           // así lo muestra la grilla al empezar a editar (formato N2)
        [TestCase("3,900.00", 3900)]
        [TestCase("  12,5  ", 12.5)]
        [TestCase("0", 0)]
        [TestCase("10,555", 10.56)]            // se guarda con 2 decimales, como Agregar / Modificar
        public void Precio_ValidoSeLeeBien(string escrito, double esperado)
        {
            var v = EdicionRapidaArticulo.Validar(CampoEdicionRapida.PrecioVenta, escrito, 1m);

            Assert.That(v.EsValida, Is.True, v.Mensaje);
            Assert.That(v.Valor, Is.EqualTo((decimal)esperado));
            Assert.That(v.HayCambio, Is.True);
        }

        [TestCase("-1")]
        [TestCase("-0,01")]
        public void Precio_NegativoSeRechaza(string escrito)
        {
            var v = EdicionRapidaArticulo.Validar(CampoEdicionRapida.PrecioCosto, escrito, 10m);

            Assert.That(v.EsValida, Is.False);
            Assert.That(v.HayCambio, Is.False);
            Assert.That(v.Mensaje, Does.Contain("negativo"));
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase(null)]
        [TestCase("abc")]
        [TestCase("12abc")]
        [TestCase("1,2,3")]
        [TestCase("$ 100")]
        [TestCase("1e5")]
        [TestCase("'; DROP TABLE ARTICULOS; --")]
        public void Precio_TextoQueNoEsNumeroSeRechaza(string escrito)
        {
            var v = EdicionRapidaArticulo.Validar(CampoEdicionRapida.PrecioVenta, escrito, 10m);

            Assert.That(v.EsValida, Is.False);
            Assert.That(v.HayCambio, Is.False);
            Assert.That(v.Mensaje, Does.Contain("precio de venta"));
        }

        [Test]
        public void Precio_DemasiadoGrandeSeRechaza()
        {
            var v = EdicionRapidaArticulo.Validar(CampoEdicionRapida.PrecioVenta, "9999999999999", 10m);

            Assert.That(v.EsValida, Is.False);
        }

        [TestCase("3.900,00", 3900)]
        [TestCase("3900", 3900)]
        [TestCase("3900,001", 3900)]           // redondeado a 2 decimales es el mismo precio
        public void Precio_IgualAlQueTeniaNoEsCambio(string escrito, double original)
        {
            var v = EdicionRapidaArticulo.Validar(CampoEdicionRapida.PrecioVenta, escrito, (decimal)original);

            Assert.That(v.EsValida, Is.True);
            Assert.That(v.HayCambio, Is.False);
        }

        [Test]
        public void Precio_OriginalConCuatroDecimales_SeComparaRedondeado()
        {
            // La columna es money: un precio viejo puede tener 4 decimales y la grilla mostrar 10,56.
            var v = EdicionRapidaArticulo.Validar(CampoEdicionRapida.PrecioVenta, "10,56", 10.5555m);

            Assert.That(v.HayCambio, Is.False);
        }

        // ---------- Stock ----------

        [TestCase("0", 0)]
        [TestCase("16", 16)]
        [TestCase(" 250 ", 250)]
        public void Stock_EnteroValido(string escrito, int esperado)
        {
            var v = EdicionRapidaArticulo.Validar(CampoEdicionRapida.Stock, escrito, 1m);

            Assert.That(v.EsValida, Is.True);
            Assert.That(v.Valor, Is.EqualTo((decimal)esperado));
        }

        [TestCase("-1")]
        [TestCase("2,5")]
        [TestCase("2.5")]
        [TestCase("1.000")]
        [TestCase("abc")]
        [TestCase("")]
        [TestCase("99999999999")]            // no entra en un int
        public void Stock_InvalidoSeRechaza(string escrito)
        {
            var v = EdicionRapidaArticulo.Validar(CampoEdicionRapida.Stock, escrito, 5m);

            Assert.That(v.EsValida, Is.False);
            Assert.That(v.Mensaje, Does.Contain("stock"));
        }

        [Test]
        public void Stock_IgualAlQueTeniaNoEsCambio()
        {
            var v = EdicionRapidaArticulo.Validar(CampoEdicionRapida.Stock, "16", 16m);

            Assert.That(v.EsValida, Is.True);
            Assert.That(v.HayCambio, Is.False);
        }

        // ---------- Negocio: sin cambios no hay SQL, valores fuera de rango no llegan a la base ----------
        // (Ninguna de estas llamadas abre una conexión: pasan aunque no haya base de datos.)

        [Test]
        public void Negocio_SinCambios_NoEjecutaSql()
        {
            var negocio = new ArticuloNegocio();

            Assert.That(negocio.ActualizarStock(123, 7, 7).Estado, Is.EqualTo(EstadoEdicionRapida.SinCambios));
            Assert.That(negocio.ActualizarPrecioVenta(123, 10m, 10m).Estado, Is.EqualTo(EstadoEdicionRapida.SinCambios));
            Assert.That(negocio.ActualizarPrecioCosto(123, 10.5555m, 10.56m).Estado, Is.EqualTo(EstadoEdicionRapida.SinCambios));
        }

        [Test]
        public void Negocio_ValoresNegativosOIdInvalido_SeRechazanSinTocarLaBase()
        {
            var negocio = new ArticuloNegocio();

            Assert.Throws<ArgumentOutOfRangeException>(() => negocio.ActualizarStock(1, 5, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => negocio.ActualizarPrecioVenta(1, 5m, -0.01m));
            Assert.Throws<ArgumentOutOfRangeException>(() => negocio.ActualizarPrecioCosto(1, 5m, ReglasEdicionRapida.PrecioMaximo + 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => negocio.ActualizarStock(0, 5, 6));
            Assert.Throws<ArgumentOutOfRangeException>(() => negocio.ActualizarPrecioVenta(-3, 5m, 6m));
        }
    }

    // La grilla de la pantalla Artículos: qué columnas quedan editables y qué pasa con lo inválido o sin cambios.
    // No se muestra la ventana ni se dispara Load (que lee la base).
    [TestFixture]
    [NUnit.Framework.Category("Unitaria")]
    [Apartment(ApartmentState.STA)]
    [SetCulture("es-AR")]
    public class GrillaArticulosEdicionTests
    {
        private static readonly BindingFlags Privado = BindingFlags.NonPublic | BindingFlags.Instance;

        private static DataGridView Grilla(Form1 pantalla)
        {
            return (DataGridView)typeof(Form1).GetField("dgvArticulos", Privado).GetValue(pantalla);
        }

        private static void Invocar(Form1 pantalla, string metodo, params object[] argumentos)
        {
            typeof(Form1).GetMethod(metodo, Privado).Invoke(pantalla, argumentos);
        }

        // Id que no existe en ninguna base: si por error se llegara a ejecutar SQL, la celda quedaría marcada
        // con "ya no existe" o "No se pudo guardar".
        private static List<Articulos> Lista()
        {
            return new List<Articulos>
            {
                new Articulos
                {
                    Id = int.MaxValue, codigo = "QA1", Nombre = "Prueba", Descripcion = "d",
                    Marca = new Marca { Id = 1, Descripcion = "M" }, Categoria = new categoria { Id = 1, Descripcion = "R" },
                    PrecioCosto = 2900m, Precio = 3900m, Stock = 16
                }
            };
        }

        private static Form1 PantallaConLista(out DataGridView grilla, out List<Articulos> lista)
        {
            var pantalla = new Form1();
            pantalla.CreateControl();
            grilla = Grilla(pantalla);
            lista = Lista();
            grilla.DataSource = lista;
            return pantalla;
        }

        [Test]
        public void SoloPrecioCostoPrecioVentaYStockSonEditables()
        {
            DataGridView grilla;
            List<Articulos> lista;
            using (PantallaConLista(out grilla, out lista))
            {
                Assume.That(grilla.Columns.Count, Is.GreaterThan(0), "la grilla no generó columnas sin mostrarse");

                Assert.That(grilla.ReadOnly, Is.False);
                var editables = grilla.Columns.Cast<DataGridViewColumn>().Where(c => !c.ReadOnly).Select(c => c.DataPropertyName);
                Assert.That(editables, Is.EquivalentTo(new[] { "PrecioCosto", "Precio", "Stock" }));
            }
        }

        [TestCase("Nombre")]
        [TestCase("codigo")]
        public void EmpezarAEditarUnaColumnaDeSoloLectura_SeCancela(string propiedad)
        {
            DataGridView grilla;
            List<Articulos> lista;
            using (var pantalla = PantallaConLista(out grilla, out lista))
            {
                Assume.That(grilla.Columns.Count, Is.GreaterThan(0));
                int columna = grilla.Columns.Cast<DataGridViewColumn>().First(c => c.DataPropertyName == propiedad).Index;

                var e = new DataGridViewCellCancelEventArgs(columna, 0);
                Invocar(pantalla, "DgvArticulos_CellBeginEdit", grilla, e);

                Assert.That(e.Cancel, Is.True);
            }
        }

        // Recorre la edición como lo hace la grilla: empezar, confirmar (CellParsing) y terminar.
        private static DataGridViewCellParsingEventArgs Editar(Form1 pantalla, DataGridView grilla, string propiedad, string escrito)
        {
            int columna = grilla.Columns.Cast<DataGridViewColumn>().First(c => c.DataPropertyName == propiedad).Index;

            var inicio = new DataGridViewCellCancelEventArgs(columna, 0);
            Invocar(pantalla, "DgvArticulos_CellBeginEdit", grilla, inicio);
            Assert.That(inicio.Cancel, Is.False, "la columna tiene que poder editarse");

            Type tipo = grilla.Columns[columna].ValueType;
            var parseo = new DataGridViewCellParsingEventArgs(0, columna, escrito, tipo, grilla.Columns[columna].InheritedStyle);
            Invocar(pantalla, "DgvArticulos_CellParsing", grilla, parseo);
            Invocar(pantalla, "DgvArticulos_CellEndEdit", grilla, new DataGridViewCellEventArgs(columna, 0));
            return parseo;
        }

        private static string Aviso(Form1 pantalla)
        {
            return (string)typeof(Form1).GetProperty("TextoAvisoEdicion", Privado).GetValue(pantalla);
        }

        private static string ErrorDe(DataGridView grilla, string propiedad)
        {
            int columna = grilla.Columns.Cast<DataGridViewColumn>().First(c => c.DataPropertyName == propiedad).Index;
            return grilla[columna, 0].ErrorText;
        }

        [TestCase("Precio", "abc")]
        [TestCase("Precio", "-5")]
        [TestCase("PrecioCosto", "")]
        [TestCase("Stock", "2,5")]
        [TestCase("Stock", "-1")]
        public void ValorInvalido_VuelveAlOriginalYMarcaLaCelda(string propiedad, string escrito)
        {
            DataGridView grilla;
            List<Articulos> lista;
            using (var pantalla = PantallaConLista(out grilla, out lista))
            {
                Assume.That(grilla.Columns.Count, Is.GreaterThan(0));

                var parseo = Editar(pantalla, grilla, propiedad, escrito);

                Assert.That(parseo.ParsingApplied, Is.True, "la grilla no tiene que intentar leerlo por su cuenta (DataError)");
                Assert.That(Convert.ToDecimal(parseo.Value), Is.EqualTo(EdicionRapidaArticulo.ValorDe(lista[0],
                    propiedad == "Stock" ? CampoEdicionRapida.Stock : propiedad == "Precio" ? CampoEdicionRapida.PrecioVenta : CampoEdicionRapida.PrecioCosto)));
                Assert.That(lista[0].PrecioCosto, Is.EqualTo(2900m));
                Assert.That(lista[0].Precio, Is.EqualTo(3900m));
                Assert.That(lista[0].Stock, Is.EqualTo(16));
                Assert.That(ErrorDe(grilla, propiedad), Does.Contain("Se dejó el valor anterior"));
                Assert.That(ErrorDe(grilla, propiedad), Does.Not.Contain("ya no existe").And.Not.Contain("No se pudo guardar"),
                    "no se tuvo que ejecutar ningún SQL");
                Assert.That(Aviso(pantalla), Does.Contain("Se dejó el valor anterior"), "el motivo se ve sin usar el mouse");
            }
        }

        [TestCase("Precio", "3.900,00")]
        [TestCase("Precio", "3900")]
        [TestCase("PrecioCosto", "2900,00")]
        [TestCase("Stock", "16")]
        public void ValorSinCambios_NoTocaLaBaseNiMarcaNada(string propiedad, string escrito)
        {
            DataGridView grilla;
            List<Articulos> lista;
            using (var pantalla = PantallaConLista(out grilla, out lista))
            {
                Assume.That(grilla.Columns.Count, Is.GreaterThan(0));

                Editar(pantalla, grilla, propiedad, escrito);

                Assert.That(ErrorDe(grilla, propiedad), Is.Empty, "con el mismo valor no se ejecuta SQL ni se marca error");
                Assert.That(Aviso(pantalla), Does.StartWith("Sin cambios"));
                Assert.That(lista[0].Precio, Is.EqualTo(3900m));
                Assert.That(lista[0].Stock, Is.EqualTo(16));
            }
        }

        [Test]
        public void DobleEnterSinTocarElTexto_AvisaSinCambiosYNoGuarda()
        {
            // Sin tocar el texto la grilla no valida ni convierte: solo empieza y termina la edición.
            DataGridView grilla;
            List<Articulos> lista;
            using (var pantalla = PantallaConLista(out grilla, out lista))
            {
                Assume.That(grilla.Columns.Count, Is.GreaterThan(0));
                int columna = grilla.Columns.Cast<DataGridViewColumn>().First(c => c.DataPropertyName == "Stock").Index;

                Invocar(pantalla, "DgvArticulos_CellBeginEdit", grilla, new DataGridViewCellCancelEventArgs(columna, 0));
                Invocar(pantalla, "DgvArticulos_CellEndEdit", grilla, new DataGridViewCellEventArgs(columna, 0));

                Assert.That(Aviso(pantalla), Does.StartWith("Sin cambios"));
                Assert.That(ErrorDe(grilla, "Stock"), Is.Empty);
                Assert.That(lista[0].Stock, Is.EqualTo(16));
            }
        }

        [Test]
        public void ConfirmarConPuntoDecimal_NoSeLeeComoMiles()
        {
            // Solo se comprueba lo que la grilla recibe al confirmar (el guardado se prueba en integración).
            DataGridView grilla;
            List<Articulos> lista;
            using (var pantalla = PantallaConLista(out grilla, out lista))
            {
                Assume.That(grilla.Columns.Count, Is.GreaterThan(0));
                int columna = grilla.Columns.Cast<DataGridViewColumn>().First(c => c.DataPropertyName == "Precio").Index;

                Invocar(pantalla, "DgvArticulos_CellBeginEdit", grilla, new DataGridViewCellCancelEventArgs(columna, 0));
                var parseo = new DataGridViewCellParsingEventArgs(0, columna, "10.50", typeof(decimal), grilla.Columns[columna].InheritedStyle);
                Invocar(pantalla, "DgvArticulos_CellParsing", grilla, parseo);

                Assert.That(parseo.Value, Is.EqualTo(10.5m));
            }
        }
    }
}
