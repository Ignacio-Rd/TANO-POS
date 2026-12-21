using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Dominio;
using Negocio_;
using NUnit.Framework;
using TPFinalNivel2_RuizDiaz;

namespace POS.Pruebas.Unitarias
{
    // Pantalla de cambio de precios: la X de cada fila de "Productos a modificar", "Deshacer" / Ctrl+Z y que los
    // quitados se olviden al cambiar el filtro, en modo Marca y modo Categoría (rubro). Sin base: no se dispara Load
    // (se cargan los combos acá) y la consulta de la lista se reemplaza por una lista armada en la prueba.
    [TestFixture]
    [Category("Unitaria")]
    [Apartment(ApartmentState.STA)]
    [SetCulture("es-AR")]
    public class QuitarDeLaListaPantallaTests
    {
        private static readonly BindingFlags Privado = BindingFlags.NonPublic | BindingFlags.Instance;
        private static readonly Type Tipo = typeof(Cambiar_Precio_Por_Marca);

        private SynchronizationContext _contextoAnterior;
        private Cambiar_Precio_Por_Marca _pantalla;
        private readonly List<AlcanceAjuste> _consultas = new List<AlcanceAjuste>();

        [SetUp]
        public void Preparar()
        {
            _contextoAnterior = SynchronizationContext.Current;
            _consultas.Clear();
            _errores.Clear();
            // Sin esto, un error dentro de un evento abre la ventana "Excepción no controlada" y la prueba se cuelga.
            Application.ThreadException += GuardarError;
        }

        [TearDown]
        public void Limpiar()
        {
            Application.ThreadException -= GuardarError;
            if (_pantalla != null) _pantalla.Dispose();
            _pantalla = null;
            SynchronizationContext.SetSynchronizationContext(_contextoAnterior);
            Assert.That(_errores, Is.Empty, "un evento de la pantalla lanzó un error: " + string.Join("\n\n", _errores));
        }

        private readonly List<string> _errores = new List<string>();

        private void GuardarError(object sender, ThreadExceptionEventArgs e)
        {
            _errores.Add(e.Exception.ToString());
        }

        // ---------- Armado de la pantalla sin base ----------

        private static T Campo<T>(object pantalla, string nombre)
        {
            return (T)Tipo.GetField(nombre, Privado).GetValue(pantalla);
        }

        private static object Invocar(object pantalla, string metodo, params object[] argumentos)
        {
            return Tipo.GetMethod(metodo, Privado, null, argumentos.Select(a => a.GetType()).ToArray(), null).Invoke(pantalla, argumentos);
        }

        // Cada consulta devuelve 3 artículos propios del filtro (ids distintos por rubro/marca) más uno por cada
        // código exceptuado de menos, para que se note que la lista cambió.
        private List<FilaVistaPrevia> BuscarFalso(AlcanceAjuste alcance)
        {
            lock (_consultas) _consultas.Add(alcance);
            int baseId = alcance.IdSeleccion * 100 + alcance.IdMarcaExcluida * 10;
            int cantidad = alcance.Tipo == "CODIGO" ? 1 : 30;
            return Enumerable.Range(1, cantidad).Select(i => new FilaVistaPrevia
            {
                Id = baseId + i,
                Codigo = "C" + (baseId + i),
                Nombre = "[DEMO] Artículo de prueba con nombre largo " + (baseId + i).ToString("000"),
                Stock = i,
                PrecioCosto = 10000m + i,
                Precio = 12510m + i
            }).ToList();
        }

        private Cambiar_Precio_Por_Marca Pantalla(Cambiar_Precio_Por_Marca.ModoAumento modo)
        {
            ContextoDeVentanas();
            var pantalla = new Cambiar_Precio_Por_Marca(modo);
            _pantalla = pantalla;

            // Sin Load: no se consulta la base para llenar los combos.
            var load = (EventHandler)Delegate.CreateDelegate(typeof(EventHandler), pantalla, Tipo.GetMethod("Cambiar_Precio_Por_Marca_Load", Privado));
            pantalla.Load -= load;
            Func<AlcanceAjuste, List<FilaVistaPrevia>> buscar = BuscarFalso;
            Tipo.GetField("_buscarVistaPrevia", Privado).SetValue(pantalla, buscar);

            // Fuera de la pantalla y transparente: hace falta que exista para tener foco y medidas reales.
            pantalla.StartPosition = FormStartPosition.Manual;
            pantalla.Location = new Point(-4000, -4000);
            pantalla.ShowInTaskbar = false;
            pantalla.Opacity = 0;
            pantalla.Show();

            var combo = Campo<ComboBox>(pantalla, "CbxMarca");
            combo.ValueMember = "Id";
            combo.DisplayMember = "Descripcion";
            if (modo == Cambiar_Precio_Por_Marca.ModoAumento.Categoria)
            {
                combo.DataSource = new List<categoria>
                {
                    new categoria { Id = 0, Descripcion = "— TODOS LOS RUBROS —" },
                    new categoria { Id = 4, Descripcion = "Bebidas" },
                    new categoria { Id = 5, Descripcion = "Almacén" }
                };
                var marcaEx = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, ValueMember = "Id", DisplayMember = "Descripcion" };
                pantalla.Controls.Add(marcaEx);
                marcaEx.DataSource = new List<Marca> { new Marca { Id = 0, Descripcion = "(ninguna)" }, new Marca { Id = 9, Descripcion = "Coca" } };
                Tipo.GetField("_cbxMarcaExcluida", Privado).SetValue(pantalla, marcaEx);
            }
            else if (modo == Cambiar_Precio_Por_Marca.ModoAumento.Marca)
            {
                combo.DataSource = new List<Marca> { new Marca { Id = 1, Descripcion = "Coca" }, new Marca { Id = 2, Descripcion = "Pepsi" } };
            }

            if (modo != Cambiar_Precio_Por_Marca.ModoAumento.Producto)
            {
                var codigos = new TextBox();
                pantalla.Controls.Add(codigos);
                Tipo.GetField("_txtCodigosExcluidos", Privado).SetValue(pantalla, codigos);
            }

            Invocar(pantalla, "ConectarVistaPrevia");
            EsperarLista(pantalla);
            return pantalla;
        }

        // Procesa mensajes hasta que la lista termine de cargarse (consulta async y la espera de 300 ms al escribir).
        private void EsperarLista(Cambiar_Precio_Por_Marca pantalla, int consultasEsperadas = -1)
        {
            var espera = Campo<System.Windows.Forms.Timer>(pantalla, "_esperaVistaPrevia");
            var reloj = Stopwatch.StartNew();
            Func<bool> listo = () =>
                !espera.Enabled &&
                Campo<string>(pantalla, "_avisoVistaPrevia") != "Buscando productos…" &&
                (consultasEsperadas < 0 || _consultas.Count >= consultasEsperadas);
            while (!listo() && reloj.ElapsedMilliseconds < 5000)
            {
                Application.DoEvents();
                Thread.Sleep(5);
            }
            Application.DoEvents();
            ContextoDeVentanas();
            Assert.That(listo(), Is.True, "la lista no terminó de cargarse");
        }

        // CargarVistaPrevia es async: la respuesta tiene que volver por la cola de mensajes de este hilo, como en la
        // aplicación. Fuera de Application.Run el contexto de WinForms no se mantiene (NUnit no lo pasa de SetUp a la
        // prueba y Application.DoEvents deja el anterior al terminar): sin él, la respuesta tocaba la grilla desde
        // otro hilo. Se reinstala antes de cada cambio que dispara una consulta.
        private static void ContextoDeVentanas()
        {
            if (!(SynchronizationContext.Current is WindowsFormsSynchronizationContext))
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        }

        private static DataGridView Grilla(Cambiar_Precio_Por_Marca p) { return Campo<DataGridView>(p, "_dgvVistaPrevia"); }
        // TarjetaPanel es interna del ejecutable: se lee su título por reflexión.
        private sealed class VistaPanel
        {
            private readonly Panel _panel;
            public VistaPanel(Panel panel) { _panel = panel; }
            public string Titulo { get { return (string)_panel.GetType().GetProperty("Titulo").GetValue(_panel); } }
            public bool ContainsFocus { get { return _panel.ContainsFocus; } }
        }

        private static VistaPanel Panel(Cambiar_Precio_Por_Marca p) { return new VistaPanel(Campo<Panel>(p, "_panelVistaPrevia")); }
        private static Button Deshacer(Cambiar_Precio_Por_Marca p) { return Campo<Button>(p, "_btnDeshacerQuitado"); }

        private string Estado(Cambiar_Precio_Por_Marca p)
        {
            return "estado: \"" + Campo<Label>(p, "_lblEstadoVistaPrevia").Text + "\", consultas: " + _consultas.Count +
                   ", filas: " + Grilla(p).RowCount + ", quitados: " + Exclusiones(p).Cantidad;
        }
        private static ExclusionesManuales Exclusiones(Cambiar_Precio_Por_Marca p) { return Campo<ExclusionesManuales>(p, "_exclusiones"); }

        private static List<string> Codigos(Cambiar_Precio_Por_Marca p)
        {
            return Grilla(p).Rows.Cast<DataGridViewRow>()
                .Select(r => (string)r.DataBoundItem.GetType().GetProperty("Codigo").GetValue(r.DataBoundItem))
                .ToList();
        }

        private static string CodigoDeLaFila(Cambiar_Precio_Por_Marca p, int fila)
        {
            return Codigos(p)[fila];
        }

        // Como un clic en la X: pasa por el evento CellClick de la grilla.
        private static void ClicEnX(Cambiar_Precio_Por_Marca p, int fila)
        {
            DataGridView grilla = Grilla(p);
            int columna = grilla.Columns["colQuitar"].Index;
            typeof(DataGridView).GetMethod("OnCellClick", Privado).Invoke(grilla, new object[] { new DataGridViewCellEventArgs(columna, fila) });
        }

        private static bool Atajo(Cambiar_Precio_Por_Marca p, Keys teclas)
        {
            var msg = new Message();
            object[] args = { msg, teclas };
            return (bool)Tipo.GetMethod("ProcessCmdKey", Privado).Invoke(p, args);
        }

        // ---------- Quitar ----------

        [TestCase(Cambiar_Precio_Por_Marca.ModoAumento.Marca)]
        [TestCase(Cambiar_Precio_Por_Marca.ModoAumento.Categoria)]
        public void X_QuitaLaFilaYActualizaElContador(Cambiar_Precio_Por_Marca.ModoAumento modo)
        {
            var p = Pantalla(modo);
            Assert.That(Panel(p).Titulo, Is.EqualTo("Productos a modificar (30)"));
            Assert.That(Deshacer(p).Enabled, Is.False, "sin nada quitado, Deshacer está apagado");
            string tercera = CodigoDeLaFila(p, 2);
            string textoCodigos = Campo<TextBox>(p, "_txtCodigosExcluidos").Text;

            ClicEnX(p, 2);

            Assert.That(Panel(p).Titulo, Is.EqualTo("Productos a modificar (29)"));
            Assert.That(Codigos(p), Does.Not.Contain(tercera));
            Assert.That(Deshacer(p).Enabled, Is.True);
            Assert.That(Campo<Label>(p, "_lblEstadoVistaPrevia").Text, Does.Contain("1 producto quitado"));
            Assert.That(Campo<TextBox>(p, "_txtCodigosExcluidos").Text, Is.EqualTo(textoCodigos), "no se escribe en EXCEPTO CÓDIGOS");
        }

        [Test]
        public void X_EnOtraColumna_NoQuitaNada()
        {
            var p = Pantalla(Cambiar_Precio_Por_Marca.ModoAumento.Marca);
            DataGridView grilla = Grilla(p);

            typeof(DataGridView).GetMethod("OnCellClick", Privado)
                .Invoke(grilla, new object[] { new DataGridViewCellEventArgs(grilla.Columns["colNombre"].Index, 0) });

            Assert.That(grilla.RowCount, Is.EqualTo(30));
        }

        [Test]
        public void Producto_X_QuitaElUnicoProducto()
        {
            var p = Pantalla(Cambiar_Precio_Por_Marca.ModoAumento.Producto);
            Campo<TextBox>(p, "txtCodigoBarras").Text = "779";
            EsperarLista(p, 1);
            Assert.That(Grilla(p).RowCount, Is.EqualTo(1));

            ClicEnX(p, 0);

            Assert.That(Grilla(p).RowCount, Is.EqualTo(0));
            Assert.That(Panel(p).Titulo, Is.EqualTo("Productos a modificar (0)"));
            Assert.That(Campo<Label>(p, "_lblEstadoVistaPrevia").Text, Does.Contain("Quitaste todos"));
        }

        // ---------- Deshacer ----------

        [TestCase(Cambiar_Precio_Por_Marca.ModoAumento.Marca)]
        [TestCase(Cambiar_Precio_Por_Marca.ModoAumento.Categoria)]
        public void Deshacer_DevuelveElUltimoQuitadoASuLugar(Cambiar_Precio_Por_Marca.ModoAumento modo)
        {
            var p = Pantalla(modo);
            List<string> original = Codigos(p);

            ClicEnX(p, 5);
            ClicEnX(p, 0);

            Deshacer(p).PerformClick();
            Assert.That(Codigos(p).First(), Is.EqualTo(original[0]), "volvió el último quitado, en su lugar");
            Assert.That(Codigos(p), Does.Not.Contain(original[5]));
            Assert.That(Panel(p).Titulo, Is.EqualTo("Productos a modificar (29)"));
            Assert.That(Deshacer(p).Enabled, Is.True);

            Deshacer(p).PerformClick();
            Assert.That(Codigos(p), Is.EqualTo(original));
            Assert.That(Deshacer(p).Enabled, Is.False, "con la pila vacía se apaga");
        }

        [Test]
        public void CtrlZ_ConElFocoEnLaLista_Deshace()
        {
            var p = Pantalla(Cambiar_Precio_Por_Marca.ModoAumento.Marca);
            ClicEnX(p, 3);
            Grilla(p).Focus();
            Assume.That(Panel(p).ContainsFocus, "la ventana de prueba no pudo tomar el foco");

            Assert.That(Atajo(p, Keys.Control | Keys.Z), Is.True);

            Assert.That(Grilla(p).RowCount, Is.EqualTo(30), Estado(p));
            Assert.That(Deshacer(p).Enabled, Is.False, Estado(p));
        }

        [Test]
        public void CtrlZ_EnUnCuadroDeTextoDeLaIzquierda_NoDeshaceLaLista()
        {
            var p = Pantalla(Cambiar_Precio_Por_Marca.ModoAumento.Marca);
            ClicEnX(p, 3);
            var valor = Campo<TextBox>(p, "TxtPorcentajeyocifra");
            valor.Focus();
            Assume.That(valor.Focused, "la ventana de prueba no pudo tomar el foco");

            Assert.That(Atajo(p, Keys.Control | Keys.Z), Is.False, "Ctrl+Z sigue siendo del cuadro de texto");
            Assert.That(Grilla(p).RowCount, Is.EqualTo(29));
        }

        [Test]
        public void Supr_ConElFocoEnLaLista_QuitaLaFilaElegida()
        {
            var p = Pantalla(Cambiar_Precio_Por_Marca.ModoAumento.Marca);
            DataGridView grilla = Grilla(p);
            grilla.Focus();
            Assume.That(grilla.Focused, "la ventana de prueba no pudo tomar el foco");
            grilla.CurrentCell = grilla.Rows[4].Cells["colNombre"];
            string quinta = CodigoDeLaFila(p, 4);

            Assert.That(Atajo(p, Keys.Delete), Is.True);

            Assert.That(Codigos(p), Does.Not.Contain(quinta));
            Assert.That(grilla.RowCount, Is.EqualTo(29));
        }

        // ---------- Limpiar al cambiar el filtro ----------

        [Test]
        public void Marca_CambiarDeMarca_OlvidaLosQuitados()
        {
            var p = Pantalla(Cambiar_Precio_Por_Marca.ModoAumento.Marca);
            ClicEnX(p, 0);
            ClicEnX(p, 0);

            int antes = _consultas.Count;
            Campo<ComboBox>(p, "CbxMarca").SelectedIndex = 1;
            EsperarLista(p, antes + 1);

            Assert.That(Exclusiones(p).Cantidad, Is.EqualTo(0));
            Assert.That(Deshacer(p).Enabled, Is.False, Estado(p));
            Assert.That(Grilla(p).RowCount, Is.EqualTo(30), Estado(p));
            Assert.That(Panel(p).Titulo, Is.EqualTo("Productos a modificar (30)"));
        }

        [Test]
        public void Marca_CambiarLosCodigosExceptuados_OlvidaLosQuitados()
        {
            var p = Pantalla(Cambiar_Precio_Por_Marca.ModoAumento.Marca);
            ClicEnX(p, 0);
            int antes = _consultas.Count;

            Campo<TextBox>(p, "_txtCodigosExcluidos").Text = "C999";
            EsperarLista(p, antes + 1);

            Assert.That(Exclusiones(p).Cantidad, Is.EqualTo(0));
            Assert.That(Grilla(p).RowCount, Is.EqualTo(30), Estado(p));
        }

        [Test]
        public void Marca_ComaDeMasEnLosCodigos_NoOlvidaLosQuitados()
        {
            var p = Pantalla(Cambiar_Precio_Por_Marca.ModoAumento.Marca);
            var codigos = Campo<TextBox>(p, "_txtCodigosExcluidos");
            codigos.Text = "C999";
            EsperarLista(p, 2);
            ClicEnX(p, 0);

            codigos.Text = "C999, ";
            EsperarLista(p, 3);

            Assert.That(Exclusiones(p).Cantidad, Is.EqualTo(1));
            Assert.That(Grilla(p).RowCount, Is.EqualTo(29));
        }

        [Test]
        public void Categoria_CambiarDeRubro_OlvidaLosQuitados()
        {
            var p = Pantalla(Cambiar_Precio_Por_Marca.ModoAumento.Categoria);
            ClicEnX(p, 1);
            Assert.That(Panel(p).Titulo, Is.EqualTo("Productos a modificar (29)"));

            int antes = _consultas.Count;
            Campo<ComboBox>(p, "CbxMarca").SelectedIndex = 2;
            EsperarLista(p, antes + 1);

            Assert.That(Exclusiones(p).Cantidad, Is.EqualTo(0));
            Assert.That(Deshacer(p).Enabled, Is.False, Estado(p));
            Assert.That(Panel(p).Titulo, Is.EqualTo("Productos a modificar (30)"));
        }

        [Test]
        public void Categoria_CambiarLaMarcaExceptuada_OlvidaLosQuitados()
        {
            var p = Pantalla(Cambiar_Precio_Por_Marca.ModoAumento.Categoria);
            ClicEnX(p, 1);

            int antes = _consultas.Count;
            Campo<ComboBox>(p, "_cbxMarcaExcluida").SelectedIndex = 1;
            EsperarLista(p, antes + 1);

            Assert.That(Exclusiones(p).Cantidad, Is.EqualTo(0));
            Assert.That(Grilla(p).RowCount, Is.EqualTo(30), Estado(p));
        }

        [Test]
        public void Categoria_CambiarLosCodigosExceptuados_OlvidaLosQuitados()
        {
            var p = Pantalla(Cambiar_Precio_Por_Marca.ModoAumento.Categoria);
            ClicEnX(p, 1);
            int antes = _consultas.Count;

            Campo<TextBox>(p, "_txtCodigosExcluidos").Text = "C001";
            EsperarLista(p, antes + 1);

            Assert.That(Exclusiones(p).Cantidad, Is.EqualTo(0));
        }

        [Test]
        public void Producto_CambiarElCodigo_OlvidaLosQuitados()
        {
            var p = Pantalla(Cambiar_Precio_Por_Marca.ModoAumento.Producto);
            var codigo = Campo<TextBox>(p, "txtCodigoBarras");
            codigo.Text = "779";
            EsperarLista(p, 1);
            ClicEnX(p, 0);

            codigo.Text = "780";
            EsperarLista(p, 2);

            Assert.That(Exclusiones(p).Cantidad, Is.EqualTo(0));
            Assert.That(Grilla(p).RowCount, Is.EqualTo(1));
        }

        [Test]
        public void CambiarElValorOElTipoDeAjuste_NoOlvidaLosQuitados()
        {
            var p = Pantalla(Cambiar_Precio_Por_Marca.ModoAumento.Categoria);
            ClicEnX(p, 1);

            Campo<TextBox>(p, "TxtPorcentajeyocifra").Text = "10";
            Campo<RadioButton>(p, "RbtnSumarSoloAVenta").Checked = true;
            EsperarLista(p);

            Assert.That(Exclusiones(p).Cantidad, Is.EqualTo(1));
            Assert.That(Panel(p).Titulo, Is.EqualTo("Productos a modificar (29)"));
        }

        // Aplicar recibe los quitados en el alcance (lo mismo que arma BtnAceptar_Click antes de llamar a Aplicar).
        [TestCase(Cambiar_Precio_Por_Marca.ModoAumento.Marca)]
        [TestCase(Cambiar_Precio_Por_Marca.ModoAumento.Categoria)]
        public void ElAlcanceParaAplicar_LlevaLosQuitadosDeLaLista(Cambiar_Precio_Por_Marca.ModoAumento modo)
        {
            var p = Pantalla(modo);
            List<string> original = Codigos(p);
            ClicEnX(p, 0);
            ClicEnX(p, 0);

            var args = new object[] { null };
            var alcance = (AlcanceAjuste)Tipo.GetMethod("ArmarAlcance", Privado).Invoke(p, args);
            Assert.That(Exclusiones(p).SincronizarFiltro(alcance), Is.False, "mismo filtro: no se pierden");
            Exclusiones(p).AplicarA(alcance);

            Assert.That(alcance.IdsExcluidos.Count, Is.EqualTo(2));
            Assert.That(alcance.ExcluidosDescripcion, Is.EqualTo(original.Take(2).ToList()));
        }

        // ---------- Tamaño: la X no tiene que pedir barra horizontal ----------

        [TestCase(Cambiar_Precio_Por_Marca.ModoAumento.Marca)]
        [TestCase(Cambiar_Precio_Por_Marca.ModoAumento.Categoria)]
        public void LaColumnaX_EntraSinBarraHorizontalYLaVentanaEntraEnLaPantallaDelCliente(Cambiar_Precio_Por_Marca.ModoAumento modo)
        {
            var p = Pantalla(modo);
            p.PerformLayout();
            DataGridView grilla = Grilla(p);

            Assert.That(grilla.Controls.OfType<VScrollBar>().Single().Visible, Is.True, "con 30 filas aparece la barra vertical");
            Assert.That(grilla.Controls.OfType<HScrollBar>().Single().Visible, Is.False, "no tiene que aparecer barra horizontal");

            int anchoUtil = grilla.ClientSize.Width - SystemInformation.VerticalScrollBarWidth;
            int anchoColumnas = grilla.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).Sum(c => c.Width);
            Assert.That(anchoColumnas, Is.LessThanOrEqualTo(anchoUtil), "las columnas no entran: la X quedaría cortada");

            Rectangle x = grilla.GetColumnDisplayRectangle(grilla.Columns["colQuitar"].Index, false);
            Assert.That(x.Width, Is.EqualTo((int)Tipo.GetField("AnchoColumnaQuitar", BindingFlags.NonPublic | BindingFlags.Static).GetRawConstantValue()), "la X se ve entera");
            Assert.That(grilla.Columns["colNombre"].Width, Is.GreaterThanOrEqualTo(100), "el nombre sigue siendo legible");

            // 1366x768 al 100 % (1366x728 útiles) y al 125 % (1093x614 útiles), con bordes y barra de título.
            Assert.That(p.Width, Is.LessThanOrEqualTo(1093));
            Assert.That(p.Height, Is.LessThanOrEqualTo(614));
        }
    }
}
