using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Dominio;
using Negocio_;
using Negocio_.Calculos;
using TPFinalNivel2_RuizDiaz.Diseno;
using TPFinalNivel2_RuizDiaz.Infraestructura;

namespace TPFinalNivel2_RuizDiaz
{
    // Pago mixto: una misma venta pagada con VARIOS medios de pago (ej.: 6.000 en efectivo y 4.000 con Mercado Pago).
    //
    // Se activa con F2 en "Cobrar venta"; si se paga con un solo medio no hace falta tocar nada (el flujo de siempre:
    // Enter para finalizar). Todo es por teclado:
    //   ← →            elegir el medio (o escribir las primeras letras: "m" -> Mercado Pago)
    //   números        el monto: la parte de la COMPRA (sin recargo) que se paga con ese medio
    //   Enter          agrega la línea; con el saldo en cero, finaliza la venta
    //   Supr           quita la última línea (Retroceso también, si el monto está vacío o es el sugerido)
    //   Esc / F2       vuelve al pago con un solo medio
    //
    // El recargo o descuento de cada medio se aplica solo sobre su parte, no sobre el total.
    // Fiar queda como flujo propio: con pago mixto el botón FIAR se deshabilita (se vuelve con Esc).
    public partial class TOTAL_A_COBRAR
    {
        private const string AyudaCobroNormal = "Enter  finalizar la venta        F2  pago mixto        Esc  volver y corregir";
        private const string AyudaCobroMixto = "←→  medio        Enter  agregar / finalizar        Supr  quitar última        Esc  volver";

        // Alto de la ventana en cada modo (el mixto necesita lugar para la lista de pagos y el saldo).
        private const int AltoNormal = 500;
        private const int AltoMixto = 540;

        // En el pago mixto la tarjeta del total es más baja que en el cobro normal. Su alto se calcula con la letra real
        // del importe (no un número fijo): así el total no se corta con letra más grande o con la escala de Windows en 125 %.
        private const float LetraTotalMixto = 28f;
        private const int AltoTarjetaTotalMixtoBase = 100;   // con el que se calculó AltoMixto

        private SesionPagoMixto _mixto;
        private bool _mixtoActivo;

        // Piezas de la pantalla que cambian al pasar a pago mixto (las arma AplicarDisenioCobro).
        private Panel _cuerpo;
        private Label _tituloCobro;
        private Label _subtituloCobro;
        private TarjetaPanel _tarjetaTotal;
        private TarjetaPanel _tarjetaMetodo;
        private TableLayoutPanel _barraBotones;
        private Label _ayudaCobro;

        private TarjetaPanel _tarjetaPagos;
        private Label _lblMedio;
        private Label _lblMontoTitulo;
        private TextBox _txtMonto;
        private Label _lblPrevia;
        private ListBox _lstPagos;
        private Label _lblSaldo;

        private bool _montoEsSugerencia;     // el monto que se ve lo puso el programa (el cajero todavía no escribió)
        private bool _avisoEsError;
        private string _busquedaMedio = string.Empty;
        private DateTime _ultimaLetra = DateTime.MinValue;

        // ================= Pantalla =================

        private TarjetaPanel CrearTarjetaPagos()
        {
            var tarjeta = new TarjetaPanel
            {
                Dock = DockStyle.Top,
                Height = 252,
                Titulo = "Pago mixto  ·  parte de la compra  →  a cobrar",
                Margin = Padding.Empty,
                Visible = false
            };

            // De abajo hacia arriba: en un contenedor con Dock=Top/Bottom el último agregado queda más cerca del borde.
            _lstPagos = new ListBox
            {
                Dock = DockStyle.Fill,
                Font = new Font("Consolas", 11f),
                BorderStyle = BorderStyle.None,
                BackColor = Color.White,
                ForeColor = Tema.Texto,
                IntegralHeight = false,
                ItemHeight = 22,
                DrawMode = DrawMode.OwnerDrawFixed,
                TabStop = false,
                SelectionMode = SelectionMode.None
            };
            _lstPagos.DrawItem += DibujarLineaDePago;
            tarjeta.Controls.Add(_lstPagos);

            // Saldo restante (siempre a la vista, abajo).
            // Dentro de cada fila el control con Dock=Fill se agrega PRIMERO: así se acomoda último y ocupa solo el lugar
            // que dejan los de Dock=Right (si se agrega al final, se acomoda primero y queda debajo de los otros).
            var filaSaldo = new Panel { Dock = DockStyle.Bottom, Height = 38, BackColor = Color.Transparent };
            filaSaldo.Controls.Add(new Label
            {
                Text = "Saldo restante",
                Dock = DockStyle.Fill,
                AutoSize = false,
                Font = Tema.Fuente(12f, true),
                ForeColor = Tema.TextoSuave,
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.Transparent
            });
            _lblSaldo = new Label
            {
                Dock = DockStyle.Right,
                Width = 330,
                AutoSize = false,
                Font = Tema.Fuente(17f, true),
                TextAlign = ContentAlignment.MiddleRight,
                BackColor = Color.Transparent
            };
            filaSaldo.Controls.Add(_lblSaldo);
            tarjeta.Controls.Add(filaSaldo);

            // Vista previa de la línea que se va a agregar (o el aviso de lo que falta / lo que salió mal)
            _lblPrevia = new Label
            {
                Dock = DockStyle.Top,
                Height = 28,
                AutoSize = false,
                Font = Tema.Fuente(10f),
                ForeColor = Tema.TextoSuave,
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.Transparent
            };
            tarjeta.Controls.Add(_lblPrevia);

            // Medio y monto (mismo orden que la fila del saldo: primero el Fill, después los de la derecha, de adentro hacia el borde)
            var filaEntrada = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = Color.Transparent };

            _lblMedio = new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = false,
                AutoEllipsis = true,
                Font = Tema.Fuente(15f, true),
                ForeColor = Tema.SeleccionTexto,
                BackColor = Tema.Seleccion,
                TextAlign = ContentAlignment.MiddleCenter
            };
            filaEntrada.Controls.Add(_lblMedio);

            filaEntrada.Controls.Add(_lblMontoTitulo = new Label
            {
                Text = "Monto  $",
                Dock = DockStyle.Right,
                Width = 92,
                AutoSize = false,
                Font = Tema.Fuente(11f, true),
                ForeColor = Tema.TextoSuave,
                TextAlign = ContentAlignment.MiddleRight,
                BackColor = Color.Transparent
            });

            _txtMonto = new TextBox
            {
                Dock = DockStyle.Right,
                Width = 190,
                Font = Tema.Fuente(18f, true),
                TextAlign = HorizontalAlignment.Right,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.White,
                ForeColor = Tema.Texto
            };
            _txtMonto.KeyPress += MontoMixto_KeyPress;
            _txtMonto.TextChanged += (s, e) => { if (_mixtoActivo) ActualizarPreviaMixta(); };
            filaEntrada.Controls.Add(_txtMonto);
            tarjeta.Controls.Add(filaEntrada);

            return tarjeta;
        }

        // Una línea de la lista: "Medio (+10%)      4.000,00  →  4.400,00" (la parte de la compra y lo que se cobra por ella).
        private void DibujarLineaDePago(object sender, DrawItemEventArgs e)
        {
            e.DrawBackground();
            if (e.Index < 0 || e.Index >= _lstPagos.Items.Count)
                return;

            var linea = _lstPagos.Items[e.Index] as PagoVenta;
            if (linea == null)
                return;

            Rectangle r = e.Bounds;
            var formato = TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;

            TextRenderer.DrawText(e.Graphics, linea.Descripcion, Tema.Fuente(11f, true), new Rectangle(r.Left + 4, r.Top, 270, r.Height),
                                  Tema.Texto, formato | TextFormatFlags.Left);
            TextRenderer.DrawText(e.Graphics, linea.MontoBase.ToString("N2"), Tema.Fuente(11f), new Rectangle(r.Left + 280, r.Top, 130, r.Height),
                                  Tema.TextoSuave, formato | TextFormatFlags.Right);
            TextRenderer.DrawText(e.Graphics, "→", Tema.Fuente(11f), new Rectangle(r.Left + 414, r.Top, 24, r.Height),
                                  Tema.TextoSuave, formato | TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(e.Graphics, linea.Total.ToString("N2"), Tema.Fuente(11f, true), new Rectangle(r.Left + 440, r.Top, 130, r.Height),
                                  Tema.Texto, formato | TextFormatFlags.Right);
        }

        // ================= Entrar y salir =================

        private void EntrarEnPagoMixto()
        {
            if (_mixtoActivo || _guardando || _ticketParaImprimir != null)
                return;

            List<Metodo_de_pago> medios;
            try
            {
                medios = new MetodoDePagoNegocio().Listametodo();
            }
            catch (Exception ex)
            {
                RegistroErrores.Registrar(ex, "Pago mixto: cargar los medios de pago");
                MessageBox.Show("No se pudieron cargar los medios de pago: " + ex.Message, "Pago mixto", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                _mixto = new SesionPagoMixto(_subtotalSinRecargo, medios, _nombreMetodo);
            }
            catch (ArgumentException)
            {
                MessageBox.Show("No hay medios de pago cargados o el importe de la venta es cero, así que no se puede repartir el pago.",
                                "Pago mixto", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _mixtoActivo = true;
            _avisoEsError = false;

            SuspendLayout();
            _tituloCobro.Visible = false;
            _subtituloCobro.Visible = false;
            _tarjetaMetodo.Visible = false;
            LblTotal.Font = Tema.Fuente(LetraTotalMixto, true);
            _tarjetaTotal.Height = AltoTarjetaTotalMixto();
            _tarjetaPagos.Visible = true;
            _ayudaCobro.Text = AyudaCobroMixto;
            BtnFiar.Enabled = false;                 // fiar es su propio flujo: se vuelve con Esc
            _cuerpo.Padding = new Padding(32, 16, 32, 12);
            ClientSize = new Size(ClientSize.Width, AltoMixto + (_tarjetaTotal.Height - AltoTarjetaTotalMixtoBase));
            ResumeLayout(true);
            CenterToScreen();

            SugerirMonto();
            RefrescarPagoMixto();
            _txtMonto.Focus();
        }

        // Lo que ocupa el título de la tarjeta y sus márgenes, más el alto de una línea del importe con la letra que tiene.
        private int AltoTarjetaTotalMixto()
        {
            int altoLinea = TextRenderer.MeasureText("$ 0.000.000,00", LblTotal.Font).Height;
            return Math.Max(AltoTarjetaTotalMixtoBase, _tarjetaTotal.Padding.Vertical + altoLinea + 4);
        }

        private void SalirDePagoMixto()
        {
            if (!_mixtoActivo)
                return;

            _mixtoActivo = false;
            _mixto = null;
            _txtMonto.Clear();

            SuspendLayout();
            _tarjetaPagos.Visible = false;
            _tarjetaMetodo.Visible = true;
            _tituloCobro.Visible = true;
            _subtituloCobro.Visible = true;
            _tarjetaTotal.Height = 150;
            _tarjetaTotal.Titulo = "Total a cobrar";
            LblTotal.Font = Tema.Fuente(40f, true);
            LblTotal.Text = totalacum.ToString("C");
            _ayudaCobro.Text = AyudaCobroNormal;
            BtnFiar.Enabled = true;
            _cuerpo.Padding = new Padding(32, 24, 32, 16);
            ClientSize = new Size(ClientSize.Width, AltoNormal);
            ResumeLayout(true);
            CenterToScreen();

            ActiveControl = button1;
        }

        // ================= Teclado =================

        // Lo llama TOTAL_A_COBRAR_KeyDown mientras el pago mixto está activo. Devuelve true si la tecla se usó acá.
        private bool ManejarTeclaMixta(KeyEventArgs e)
        {
            if (_guardando || _ticketParaImprimir != null)
                return false;

            switch (e.KeyCode)
            {
                case Keys.Enter:
                    EnterEnPagoMixto();
                    return true;

                case Keys.Escape:
                case Keys.F2:
                    SalirDePagoMixto();
                    return true;

                case Keys.Left:
                    CambiarMedio(-1);
                    return true;

                case Keys.Right:
                    CambiarMedio(+1);
                    return true;

                case Keys.Delete:
                    QuitarUltimaLinea();
                    return true;

                case Keys.Back:
                    // Retroceso borra del monto lo que se escribió; con el monto vacío (o el que sugiere el programa) quita la última línea.
                    if (_txtMonto.Text.Length == 0 || _montoEsSugerencia)
                    {
                        QuitarUltimaLinea();
                        return true;
                    }
                    return false;
            }

            return false;
        }

        private void EnterEnPagoMixto()
        {
            if (_mixto.Completa)
            {
                // Saldo en cero: Enter finaliza la venta, igual que en el cobro con un solo medio.
                button1_Click(this, EventArgs.Empty);
                return;
            }

            decimal monto;
            if (!LectorNumerico.TryMonto(_txtMonto.Text, out monto))
            {
                MostrarAviso("Escribí el monto de la compra que se paga con " + _mixto.MedioActual.MetodoPago + ".", true);
                _txtMonto.SelectAll();
                return;
            }

            string problema = _mixto.Agregar(monto);
            if (problema != null)
            {
                MostrarAviso(problema, true);
                _txtMonto.SelectAll();
                return;
            }

            _avisoEsError = false;
            SugerirMonto();
            RefrescarPagoMixto();
        }

        private void CambiarMedio(int paso)
        {
            if (_mixto.Completa)
                return;

            if (_mixto.MoverMedio(paso))
            {
                _avisoEsError = false;
                SugerirMonto();
                RefrescarPagoMixto();
            }
        }

        private void QuitarUltimaLinea()
        {
            if (_mixto.QuitarUltima())
            {
                _avisoEsError = false;
                SugerirMonto();
                RefrescarPagoMixto();
            }
        }

        // Letras: eligen el medio por su nombre ("m" -> Mercado Pago). Solo se aceptan números, coma y punto en el monto.
        private void MontoMixto_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (!_mixtoActivo)
                return;

            char c = e.KeyChar;
            if (char.IsControl(c))
                return;                                   // Retroceso, etc.

            if (char.IsDigit(c) || c == ',' || c == '.')
            {
                if (_montoEsSugerencia)
                {
                    _montoEsSugerencia = false;           // lo que sigue lo escribe el cajero (reemplaza lo sugerido, que está seleccionado)
                    _txtMonto.SelectAll();
                }
                return;
            }

            e.Handled = true;
            if (!char.IsLetter(c) || _mixto.Completa)
                return;

            if ((DateTime.Now - _ultimaLetra).TotalMilliseconds > 1500)
                _busquedaMedio = string.Empty;
            _ultimaLetra = DateTime.Now;

            _busquedaMedio += c;
            if (!_mixto.ElegirPorTexto(_busquedaMedio))
            {
                _busquedaMedio = c.ToString();
                if (!_mixto.ElegirPorTexto(_busquedaMedio))
                    return;
            }

            _avisoEsError = false;
            SugerirMonto();
            RefrescarPagoMixto();
        }

        // ================= Mostrar =================

        // Al elegir un medio (o agregar/quitar una línea) el monto se completa con lo que falta, listo para Enter o para escribir otro.
        private void SugerirMonto()
        {
            _montoEsSugerencia = true;
            decimal saldo = _mixto.Saldo;

            _txtMonto.Text = saldo > 0m ? saldo.ToString("0.00") : string.Empty;
            _txtMonto.SelectAll();
        }

        private void MostrarAviso(string texto, bool esError)
        {
            _avisoEsError = esError;
            _lblPrevia.Text = texto;
            _lblPrevia.ForeColor = esError ? Tema.Peligro : Tema.TextoSuave;
        }

        private static string NombreConPorcentaje(Metodo_de_pago medio)
        {
            if (medio.porcentaje == 0m)
                return medio.MetodoPago;

            return medio.MetodoPago + "  (" + (medio.porcentaje > 0 ? "+" : "") + medio.porcentaje.ToString("0.##") + "%)";
        }

        private void RefrescarPagoMixto()
        {
            Metodo_de_pago medio = _mixto.MedioActual;
            bool completa = _mixto.Completa;

            _lblMedio.Text = completa ? "Pago completo" : "◄   " + NombreConPorcentaje(medio) + "   ►";

            // Con el pago completo no hay nada más para escribir: el monto desaparece y el foco pasa a FINALIZAR
            // (Enter finaliza; Supr quita la última línea y el monto vuelve a aparecer).
            bool habiaFocoEnMonto = _txtMonto.Focused;
            _txtMonto.Visible = !completa;
            _lblMontoTitulo.Visible = !completa;
            if (completa)
                ActiveControl = button1;
            else if (habiaFocoEnMonto || ActiveControl == button1)
                _txtMonto.Focus();

            _lstPagos.BeginUpdate();
            _lstPagos.Items.Clear();
            foreach (PagoVenta linea in _mixto.Lineas)
                _lstPagos.Items.Add(linea);
            _lstPagos.EndUpdate();

            decimal saldo = _mixto.Saldo;
            _lblSaldo.Text = "$ " + saldo.ToString("N2");
            _lblSaldo.ForeColor = saldo > 0m ? Tema.Aviso : Tema.Exito;

            LblTotal.Text = _mixto.TotalCobrado.ToString("C");
            _tarjetaTotal.Titulo = "Total a cobrar  ·  productos $ " + _mixto.Subtotal.ToString("N2");

            ActualizarPreviaMixta();
        }

        // Debajo del monto: cuánto se cobra con el medio elegido (con su recargo) o qué hacer ahora.
        private void ActualizarPreviaMixta()
        {
            if (_mixto == null)
                return;

            if (_avisoEsError)
            {
                // Un aviso de error se queda hasta la próxima acción: no lo pisa lo que se escribe.
                if (!_txtMonto.Focused || _montoEsSugerencia)
                    return;
                _avisoEsError = false;
            }

            _lblPrevia.ForeColor = Tema.TextoSuave;

            if (_mixto.Completa)
            {
                _lblPrevia.Text = "Total a cobrar $ " + _mixto.TotalCobrado.ToString("N2") + "  ·  Enter para finalizar  ·  Supr quita la última línea";
                return;
            }

            decimal monto;
            if (!LectorNumerico.TryMonto(_txtMonto.Text, out monto))
            {
                _lblPrevia.Text = "Escribí cuánto de la compra se paga con este medio  ·  ← → o las primeras letras cambian el medio";
                return;
            }

            PagoVenta previa = _mixto.Previsualizar(monto);
            _lblPrevia.Text = previa.Recargo == 0m
                ? "Con " + previa.Metodo + ": se cobran $ " + previa.Total.ToString("N2")
                : "Con " + previa.Metodo + ": $ " + previa.MontoBase.ToString("N2") + (previa.Recargo > 0 ? " + recargo $ " : " − descuento $ ") +
                  Math.Abs(previa.Recargo).ToString("N2") + " = se cobran $ " + previa.Total.ToString("N2");
        }
    }
}
