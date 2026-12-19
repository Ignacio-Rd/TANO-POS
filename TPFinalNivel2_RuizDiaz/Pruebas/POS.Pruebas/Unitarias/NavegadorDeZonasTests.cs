using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using NUnit.Framework;
using TPFinalNivel2_RuizDiaz.Diseno;

namespace POS.Pruebas.Unitarias
{
    // Pantalla principal: ← / → saltan entre barra lateral, accesos rápidos y turno de caja (en ciclo), sin pisar
    // la escritura en el combo de cajero ni los botones deshabilitados.
    [TestFixture]
    [Category("Unitaria")]
    [Apartment(ApartmentState.STA)]
    public class NavegadorDeZonasTests
    {
        private Form _ventana;
        private Panel _barra, _accesos, _turno;
        private Button _menuVenta, _menuArticulos, _accesoVenta, _accesoFondos, _btnSumar, _btnCerrar;
        private ComboBox _combo;
        private NavegadorDeZonas _navegador;
        private Button _ultimoMenu;

        [SetUp]
        public void Preparar()
        {
            // Ventana real (fuera de la pantalla) para que el foco y la selección de texto funcionen como en la app.
            _ventana = new Form
            {
                ShowInTaskbar = false,
                StartPosition = FormStartPosition.Manual,
                Location = new Point(-3000, -3000),
                Size = new Size(900, 400)
            };

            _barra = new Panel { Dock = DockStyle.Left, Width = 200 };
            _menuVenta = AgregarBoton(_barra, "Nueva venta", 0);
            _menuArticulos = AgregarBoton(_barra, "Artículos", 40);
            _menuVenta.Enter += (s, e) => _ultimoMenu = _menuVenta;
            _menuArticulos.Enter += (s, e) => _ultimoMenu = _menuArticulos;

            _accesos = new Panel { Dock = DockStyle.Left, Width = 300 };
            _accesoVenta = AgregarBoton(_accesos, "Nueva venta", 0);
            _accesoFondos = AgregarBoton(_accesos, "Informe de fondos", 40);

            _turno = new Panel { Dock = DockStyle.Fill };
            _combo = new ComboBox { Location = new Point(0, 0), Width = 200, DropDownStyle = ComboBoxStyle.DropDown };
            _combo.Items.AddRange(new object[] { "Ana", "Luis" });
            _turno.Controls.Add(_combo);
            _btnSumar = AgregarBoton(_turno, "+ Sumar al turno", 40);
            _btnCerrar = AgregarBoton(_turno, "Cerrar caja", 80);

            _ventana.Controls.Add(_turno);
            _ventana.Controls.Add(_accesos);
            _ventana.Controls.Add(_barra);

            _navegador = new NavegadorDeZonas(
                new ZonaDeFoco("Barra lateral", _barra, () => new Control[] { _ultimoMenu, _menuVenta }),
                new ZonaDeFoco("Accesos rápidos", _accesos, () => new Control[] { _accesoVenta }),
                new ZonaDeFoco("Turno de caja", _turno, () => new Control[] { _combo, _btnSumar, _btnCerrar }));

            _ventana.Show();
            Application.DoEvents();
        }

        [TearDown]
        public void Liberar()
        {
            _ventana.Dispose();
        }

        private static Button AgregarBoton(Control contenedor, string texto, int y)
        {
            var boton = new Button { Text = texto, Location = new Point(0, y), Width = 180 };
            contenedor.Controls.Add(boton);
            return boton;
        }

        private bool Tecla(Keys tecla)
        {
            Control foco = _ventana.ActiveControl;
            bool atendida = _navegador.Procesar(tecla, foco);
            Application.DoEvents();
            return atendida;
        }

        [Test]
        public void FlechaDerecha_RecorreLasTresZonasEnCiclo()
        {
            _menuVenta.Focus();

            Assert.That(Tecla(Keys.Right), Is.True);
            Assert.That(_accesoVenta.Focused, Is.True, "accesos rápidos: primer botón");

            Assert.That(Tecla(Keys.Right), Is.True);
            Assert.That(_combo.Focused, Is.True, "turno de caja: combo de cajero");

            Assert.That(Tecla(Keys.Right), Is.True);
            Assert.That(_menuVenta.Focused, Is.True, "vuelve a la barra lateral");
        }

        [Test]
        public void FlechaIzquierda_RecorreLasTresZonasAlReves()
        {
            _menuVenta.Focus();

            Tecla(Keys.Left);
            Assert.That(_combo.Focused, Is.True, "de la barra pasa al turno de caja");

            Tecla(Keys.Left);
            Assert.That(_accesoVenta.Focused, Is.True);

            Tecla(Keys.Left);
            Assert.That(_menuVenta.Focused, Is.True);
        }

        [Test]
        public void AlVolverALaBarra_RetomaElUltimoItemUsado()
        {
            _menuArticulos.Focus();

            Tecla(Keys.Right);
            Tecla(Keys.Left);

            Assert.That(_menuArticulos.Focused, Is.True);
        }

        [Test]
        public void DesdeUnBotonDeLaZona_TambienSalta()
        {
            _accesoFondos.Focus();

            Tecla(Keys.Right);

            Assert.That(_combo.Focused, Is.True);
        }

        [Test]
        public void ComboDeshabilitado_EnfocaElPrimerBotonHabilitadoDelTurno()
        {
            _combo.Enabled = false;
            _btnSumar.Enabled = false;
            _accesoVenta.Focus();

            Tecla(Keys.Right);

            Assert.That(_btnCerrar.Focused, Is.True, "se saltean el combo y '+ Sumar al turno' deshabilitados");
        }

        [Test]
        public void ZonaSinNadaEnfocable_SeSaltea()
        {
            _combo.Enabled = false;
            _btnSumar.Enabled = false;
            _btnCerrar.Enabled = false;
            _accesoVenta.Focus();

            Tecla(Keys.Right);

            Assert.That(_menuVenta.Focused, Is.True);
        }

        [Test]
        public void ComboEnReposo_ConTodoSeleccionado_CambiaDeZona()
        {
            _combo.Focus();
            _combo.Text = "Ana";
            _combo.SelectAll();

            Assert.That(Tecla(Keys.Right), Is.True);
            Assert.That(_menuVenta.Focused, Is.True);
        }

        [Test]
        public void ComboEscribiendo_LasFlechasSonDelTexto()
        {
            _combo.Focus();
            _combo.Text = "Lu";
            _combo.Select(2, 0);   // cursor al final, como mientras se escribe

            Assert.That(Tecla(Keys.Left), Is.False);
            Assert.That(Tecla(Keys.Right), Is.False);
            Assert.That(_combo.Focused, Is.True);
        }

        [Test]
        public void ComboConAutocompletadoSugiriendo_LasFlechasSonDelTexto()
        {
            _combo.Focus();
            _combo.Text = "Luis";
            _combo.Select(1, 3);   // escribió "L" y el autocompletado agregó "uis" seleccionado

            Assert.That(Tecla(Keys.Right), Is.False);
        }

        [Test]
        public void ComboEscribiendo_ConAlt_CambiaDeZona()
        {
            _combo.Focus();
            _combo.Text = "Lu";
            _combo.Select(2, 0);

            Assert.That(Tecla(Keys.Alt | Keys.Right), Is.True);
            Assert.That(_menuVenta.Focused, Is.True);
        }

        [Test]
        public void ComboConLaListaAbierta_NuncaCambiaDeZona()
        {
            _combo.Focus();
            _combo.DroppedDown = true;
            try
            {
                Assert.That(NavegadorDeZonas.PermiteCambiarDeZona(_combo, Keys.Right), Is.False);
                Assert.That(NavegadorDeZonas.PermiteCambiarDeZona(_combo, Keys.Alt | Keys.Right), Is.False);
            }
            finally
            {
                _combo.DroppedDown = false;
            }
        }

        [TestCase(Keys.F2)]
        [TestCase(Keys.Enter)]
        [TestCase(Keys.Up)]
        [TestCase(Keys.Down)]
        [TestCase(Keys.Control | Keys.P)]
        [TestCase(Keys.Control | Keys.E)]
        [TestCase(Keys.Control | Keys.Right)]
        [TestCase(Keys.Shift | Keys.Left)]
        public void OtrasTeclas_NoSeTocan(Keys tecla)
        {
            _accesoVenta.Focus();

            Assert.That(Tecla(tecla), Is.False);
            Assert.That(_accesoVenta.Focused, Is.True);
        }

        [Test]
        public void CuadroDeTexto_LasFlechasSonDelTexto()
        {
            var texto = new TextBox();
            Assert.That(NavegadorDeZonas.PermiteCambiarDeZona(texto, Keys.Left), Is.False);
            Assert.That(NavegadorDeZonas.PermiteCambiarDeZona(texto, Keys.Alt | Keys.Left), Is.True);
            texto.Dispose();
        }

        // Ventana que atiende ← / → en ProcessCmdKey igual que FormularioPrincipal.
        private sealed class VentanaConZonas : Form
        {
            public NavegadorDeZonas Navegador;

            protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
            {
                if (Navegador != null && Navegador.Procesar(keyData, Control.FromChildHandle(msg.HWnd) ?? ActiveControl))
                    return true;
                return base.ProcessCmdKey(ref msg, keyData);
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern System.IntPtr FindWindowEx(System.IntPtr padre, System.IntPtr despuesDe, string clase, string titulo);

        // Lo mismo que hace el bucle de mensajes de la aplicación con un WM_KEYDOWN dirigido a 'hwnd'.
        private static bool EnviarTecla(Control destino, System.IntPtr hwnd, Keys tecla)
        {
            const int WM_KEYDOWN = 0x0100;
            Message msg = Message.Create(hwnd, WM_KEYDOWN, (System.IntPtr)(int)tecla, System.IntPtr.Zero);
            return destino.PreProcessControlMessage(ref msg) == PreProcessControlState.MessageProcessed;
        }

        [Test]
        public void TeclaRealEnElCuadroDeTextoDelCombo_LlegaAProcessCmdKeyYRespetaLaEdicion()
        {
            using (var ventana = new VentanaConZonas { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-3000, -3000) })
            {
                var boton = new Button { Location = new Point(0, 0) };
                var panelBoton = new Panel { Dock = DockStyle.Left, Width = 120 };
                panelBoton.Controls.Add(boton);
                var combo = new ComboBox { Location = new Point(0, 0), DropDownStyle = ComboBoxStyle.DropDown };
                var panelCombo = new Panel { Dock = DockStyle.Fill };
                panelCombo.Controls.Add(combo);
                ventana.Controls.Add(panelCombo);
                ventana.Controls.Add(panelBoton);
                ventana.Navegador = new NavegadorDeZonas(
                    new ZonaDeFoco("A", panelBoton), new ZonaDeFoco("B", panelCombo, () => new Control[] { combo }));
                ventana.Show();
                Application.DoEvents();

                // En el ComboBox editable la tecla llega a su cuadro de texto interno, no al ComboBox.
                System.IntPtr edicion = FindWindowEx(combo.Handle, System.IntPtr.Zero, "Edit", null);
                Assert.That(edicion, Is.Not.EqualTo(System.IntPtr.Zero));

                combo.Focus();
                combo.Text = "Lu";
                combo.Select(2, 0);
                Assert.That(EnviarTecla(combo, edicion, Keys.Left), Is.False, "escribiendo: la flecha es del texto");
                Assert.That(combo.Focused, Is.True);

                combo.SelectAll();
                Assert.That(EnviarTecla(combo, edicion, Keys.Right), Is.True, "en reposo: cambia de zona");
                Application.DoEvents();
                Assert.That(boton.Focused, Is.True);
            }
        }

        [TestCase(0, true, 1)]
        [TestCase(1, true, 2)]
        [TestCase(2, true, 0)]
        [TestCase(0, false, 2)]
        [TestCase(2, false, 1)]
        [TestCase(-1, true, 0)]
        [TestCase(-1, false, 2)]
        public void SiguienteIndice_EsCircular(int actual, bool haciaDerecha, int esperado)
        {
            Assert.That(NavegadorDeZonas.SiguienteIndice(actual, 1, 3, haciaDerecha), Is.EqualTo(esperado));
        }
    }
}
