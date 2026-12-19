using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Negocio_;
using Negocio_.Calculos;
using TPFinalNivel2_RuizDiaz.Diseno;
using TPFinalNivel2_RuizDiaz.Infraestructura;

namespace TPFinalNivel2_RuizDiaz
{
    // Panel "Productos a modificar" a la derecha de la pantalla de cambio de precios (por rubro, por marca o por código).
    // La lista sale de AjustePreciosNegocio.VistaPrevia, que usa el MISMO filtro que el UPDATE de "Aplicar cambios":
    // lo que se ve es exactamente lo que se va a modificar. También muestra el costo y la venta que quedarían.
    //
    // Los controles de siempre se reubican por código (sin renombrarlos ni cambiar sus eventos) para que la pantalla,
    // con la lista al costado, entre en 1366x728 y en 1093x614 (1366x768 al 125 %) con bordes y barra de título.
    public partial class Cambiar_Precio_Por_Marca
    {
        internal static readonly Size TamanoCliente = new Size(1040, 540);
        private const int Margen = 16;
        private const int AnchoIzquierda = 500;
        private const int YExcepciones = 392;
        private const int XEntradaExcepciones = 270;
        private const int EsperaAlEscribirMs = 300;

        private TarjetaPanel _panelVistaPrevia;
        private DataGridView _dgvVistaPrevia;
        private Label _lblEstadoVistaPrevia;
        private System.Windows.Forms.Timer _esperaVistaPrevia;

        private List<FilaVistaPrevia> _filasVistaPrevia = new List<FilaVistaPrevia>();
        private string _avisoVistaPrevia;          // "Elegí un rubro", "Buscando…", error: reemplaza al texto normal
        private bool _avisoEsError;
        private int _consultaVistaPrevia;          // descarta respuestas viejas si el usuario siguió escribiendo
        private bool _vistaPreviaConectada;

        // Una fila de la grilla: lo de hoy y lo que quedaría (null = sin valor válido o venta sin precio).
        private class FilaGrilla
        {
            public string Codigo { get; set; }
            public string Nombre { get; set; }
            public int Stock { get; set; }
            public decimal Costo { get; set; }
            public decimal? Venta { get; set; }
            public decimal? NuevoCosto { get; set; }
            public decimal? NuevaVenta { get; set; }
        }

        // ---------- Armado ----------

        private void ArmarVistaPrevia()
        {
            SuspendLayout();
            ClientSize = TamanoCliente;

            // Columna izquierda: los controles de siempre, más compactos.
            label1.Location = new Point(Margen, 20);
            CbxMarca.SetBounds(80, 16, 330, CbxMarca.Height);
            label3.Location = new Point(Margen, 20);
            txtCodigoBarras.SetBounds(150, 16, 220, txtCodigoBarras.Height);
            lblProducto.AutoSize = false;
            lblProducto.AutoEllipsis = true;
            lblProducto.SetBounds(Margen, 46, AnchoIzquierda, 26);

            groupBox1.SetBounds(Margen, 76, AnchoIzquierda, 232);
            UbicarOpcion(RbtnPorcentajeCostoVenta, 26);
            UbicarOpcion(RbtnMontoFijo, 54);
            UbicarOpcion(RbtnPorcentajeSoloVenta, 92);
            UbicarOpcion(RbtnSumarSoloAVenta, 120);
            UbicarOpcion(RbtnPorcentajeSoloACosto, 158);
            UbicarOpcion(RbtnSumaSoloACosto, 186);

            lblIngrese.Location = new Point(Margen, 322);
            TxtPorcentajeyocifra.SetBounds(Margen, 346, 140, TxtPorcentajeyocifra.Height);
            lblPorcenOCifra.Location = new Point(Margen + 148, 350);

            // Ingreso de mercadería (modo producto con cantidad): ocupa el lugar de las excepciones.
            lblStockEntrante.Location = new Point(Margen, YExcepciones);
            lblStock.AutoSize = false;
            lblStock.AutoEllipsis = true;
            lblStock.SetBounds(Margen + 190, YExcepciones, AnchoIzquierda - 190, 22);

            BtnAceptar.SetBounds(Margen + (AnchoIzquierda - 280) / 2, TamanoCliente.Height - Margen - 38, 280, 38);

            // Columna derecha: la lista.
            int x = Margen + AnchoIzquierda + Margen;
            _panelVistaPrevia = new TarjetaPanel
            {
                Name = "PanelVistaPrevia",
                Titulo = TituloVistaPrevia(0),
                Location = new Point(x, Margen),
                Size = new Size(TamanoCliente.Width - x - Margen, TamanoCliente.Height - 2 * Margen)
            };

            _lblEstadoVistaPrevia = new Label
            {
                Name = "LblEstadoVistaPrevia",
                Dock = DockStyle.Bottom,
                Height = 24,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.BottomLeft,
                Font = Tema.Fuente(8.5f),
                ForeColor = Tema.TextoSuave,
                BackColor = Color.Transparent
            };

            _dgvVistaPrevia = CrearGrillaVistaPrevia();

            _panelVistaPrevia.Controls.Add(_lblEstadoVistaPrevia);
            _panelVistaPrevia.Controls.Add(_dgvVistaPrevia);
            _dgvVistaPrevia.BringToFront();          // primero se acomoda la etiqueta de abajo, la grilla ocupa el resto
            Controls.Add(_panelVistaPrevia);

            _esperaVistaPrevia = new System.Windows.Forms.Timer(components) { Interval = EsperaAlEscribirMs };
            _esperaVistaPrevia.Tick += (s, e) => CargarVistaPrevia();

            ResumeLayout(true);
        }

        private static void UbicarOpcion(RadioButton opcion, int y)
        {
            opcion.Location = new Point(16, y);
        }

        private static string TituloVistaPrevia(int cantidad)
        {
            return "Productos a modificar (" + cantidad + ")";
        }

        private DataGridView CrearGrillaVistaPrevia()
        {
            var grilla = new DataGridView
            {
                Name = "DgvVistaPrevia",
                Dock = DockStyle.Fill,
                AutoGenerateColumns = false,
                TabStop = false,
                ShowCellToolTips = true,
                ScrollBars = ScrollBars.Vertical
            };
            Tema.EstilizarGrilla(grilla, 26);

            // Más compacta que las grillas grandes: tiene que entrar al costado.
            grilla.DefaultCellStyle.Font = Tema.Fuente(9f);
            grilla.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            grilla.ColumnHeadersDefaultCellStyle.Font = Tema.Fuente(8.5f, true);
            grilla.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            grilla.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grilla.ColumnHeadersHeight = 38;

            grilla.Columns.Add(Columna("Nombre", "Nombre", 0, null));
            grilla.Columns.Add(Columna("Stock", "Stock", 46, "N0"));
            grilla.Columns.Add(Columna("Costo", "Costo", 68, "N2"));
            grilla.Columns.Add(Columna("Venta", "Venta", 68, "N2"));
            grilla.Columns.Add(Columna("NuevoCosto", "Nuevo costo", 74, "N2"));
            grilla.Columns.Add(Columna("NuevaVenta", "Nueva venta", 74, "N2"));

            grilla.CellFormatting += GrillaVistaPrevia_CellFormatting;
            grilla.CellToolTipTextNeeded += GrillaVistaPrevia_CellToolTipTextNeeded;
            return grilla;
        }

        private static DataGridViewTextBoxColumn Columna(string propiedad, string titulo, int ancho, string formato)
        {
            var columna = new DataGridViewTextBoxColumn
            {
                Name = "col" + propiedad,
                DataPropertyName = propiedad,
                HeaderText = titulo,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                ReadOnly = true
            };
            if (ancho == 0)
            {
                columna.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                columna.MinimumWidth = 80;
            }
            else
            {
                columna.Width = ancho;
                columna.DefaultCellStyle.Format = formato;
                columna.DefaultCellStyle.NullValue = "—";
                columna.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                columna.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            return columna;
        }

        // ---------- Eventos ----------

        // Se conecta al final de Load, cuando los combos ya tienen sus datos (así cargarlos no dispara consultas de más).
        private void ConectarVistaPrevia()
        {
            if (_vistaPreviaConectada) return;
            _vistaPreviaConectada = true;

            CbxMarca.SelectedIndexChanged += (s, e) => CargarVistaPrevia();
            // Si se escribe algo que no está en la lista, no hay rubro/marca elegido: la lista lo avisa.
            CbxMarca.TextChanged += (s, e) => { if (CbxMarca.SelectedIndex < 0) ProgramarVistaPrevia(); };

            if (_cbxMarcaExcluida != null)
                _cbxMarcaExcluida.SelectedIndexChanged += (s, e) => CargarVistaPrevia();

            if (_txtCodigosExcluidos != null)
            {
                _txtCodigosExcluidos.TextChanged += (s, e) => ProgramarVistaPrevia();
                _txtCodigosExcluidos.KeyDown += ConsultarAlApretarEnter;
            }

            // El Enter del código de barras ya lo atiende txtCodigoBarras_KeyDown (que también actualiza la lista).
            // El nombre de arriba era del código anterior: se borra hasta el próximo Enter (la lista ya muestra el nuevo).
            txtCodigoBarras.TextChanged += (s, e) => { lblProducto.Text = ""; ProgramarVistaPrevia(); };

            // El valor y el tipo de ajuste solo cambian los precios estimados: no hace falta volver a consultar.
            TxtPorcentajeyocifra.TextChanged += (s, e) => PintarVistaPrevia();
            foreach (RadioButton opcion in groupBox1.Controls.OfType<RadioButton>())
                opcion.CheckedChanged += (s, e) => { if (((RadioButton)s).Checked) PintarVistaPrevia(); };

            CargarVistaPrevia();
        }

        private void ConsultarAlApretarEnter(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;
            e.Handled = true;
            e.SuppressKeyPress = true;   // sin el "beep" de Windows
            CargarVistaPrevia();
        }

        // Espera a que se deje de tipear (300 ms) para no consultar la base por cada letra.
        private void ProgramarVistaPrevia()
        {
            if (_esperaVistaPrevia == null) return;
            _esperaVistaPrevia.Stop();
            _esperaVistaPrevia.Start();
        }

        // ---------- Datos ----------

        private async void CargarVistaPrevia()
        {
            if (_esperaVistaPrevia == null || IsDisposed) return;
            _esperaVistaPrevia.Stop();
            int consulta = ++_consultaVistaPrevia;

            try
            {
                string faltante;
                AlcanceAjuste alcance = ArmarAlcance(out faltante);
                if (alcance == null)
                {
                    MostrarFilas(new List<FilaVistaPrevia>(), faltante, false);
                    return;
                }

                _avisoVistaPrevia = "Buscando productos…";
                _avisoEsError = false;
                PintarEstado();

                List<FilaVistaPrevia> filas = await Task.Run(() => new AjustePreciosNegocio().VistaPrevia(alcance));
                if (consulta != _consultaVistaPrevia || IsDisposed) return;   // llegó tarde: ya se pidió otra

                MostrarFilas(filas, null, false);
            }
            catch (Exception ex)
            {
                if (consulta != _consultaVistaPrevia || IsDisposed) return;
                MostrarFilas(new List<FilaVistaPrevia>(), "No se pudo cargar la lista: " + ex.Message, true);
            }
        }

        private void MostrarFilas(List<FilaVistaPrevia> filas, string aviso, bool esError)
        {
            _filasVistaPrevia = filas;
            _avisoVistaPrevia = aviso;
            _avisoEsError = esError;
            PintarVistaPrevia();
        }

        // El tipo de ajuste elegido y el valor escrito, si el valor es válido (con la misma regla que CampoValido).
        private bool TryLeerAjuste(out TipoAjustePrecio tipo, out decimal valor)
        {
            tipo = TipoAjustePrecio.PorcentajeCostoYVenta;
            valor = 0m;

            RadioButton elegido = groupBox1.Controls.OfType<RadioButton>().FirstOrDefault(r => r.Checked);
            if (elegido == null || elegido.Tag == null) return false;
            if (!LectorNumerico.TryDecimal(TxtPorcentajeyocifra.Text, out valor) || Math.Abs(valor) > LectorNumerico.MontoMaximo)
                return false;

            tipo = AjusteDePrecios.Parsear(elegido.Tag.ToString());
            return true;
        }

        // Vuelve a dibujar la lista con los precios estimados del valor que esté escrito (sin consultar la base).
        private void PintarVistaPrevia()
        {
            if (_dgvVistaPrevia == null || IsDisposed) return;

            TipoAjustePrecio tipo;
            decimal valor;
            bool estimar = TryLeerAjuste(out tipo, out valor);

            List<FilaGrilla> filas = _filasVistaPrevia.Select(f =>
            {
                PreciosAjustados nuevos = estimar ? AjusteDePrecios.Calcular(tipo, valor, f.PrecioCosto, f.Precio) : null;
                return new FilaGrilla
                {
                    Codigo = f.Codigo,
                    Nombre = f.Nombre,
                    Stock = f.Stock,
                    Costo = f.PrecioCosto,
                    Venta = f.Precio,
                    NuevoCosto = nuevos != null ? nuevos.Costo : (decimal?)null,
                    NuevaVenta = nuevos != null ? nuevos.Precio : null
                };
            }).ToList();

            // Cambiar el valor no debe mandar la lista al principio.
            int primera = _dgvVistaPrevia.RowCount > 0 ? _dgvVistaPrevia.FirstDisplayedScrollingRowIndex : -1;
            _dgvVistaPrevia.DataSource = filas;
            _dgvVistaPrevia.ClearSelection();
            if (primera > 0 && primera < filas.Count)
                _dgvVistaPrevia.FirstDisplayedScrollingRowIndex = primera;

            _panelVistaPrevia.Titulo = TituloVistaPrevia(filas.Count);
            PintarEstado(estimar);
        }

        private void PintarEstado()
        {
            TipoAjustePrecio tipo;
            decimal valor;
            PintarEstado(TryLeerAjuste(out tipo, out valor));
        }

        private void PintarEstado(bool estimando)
        {
            string texto;
            if (_avisoVistaPrevia != null)
                texto = _avisoVistaPrevia;
            else if (_filasVistaPrevia.Count == 0)
                texto = "Ningún producto cumple estos filtros: no se cambiaría nada.";
            else if (estimando)
                texto = "Nuevo costo y nueva venta: estimados con el valor ingresado.";
            else
                texto = "Ingresá un valor para ver el nuevo costo y la nueva venta.";

            _lblEstadoVistaPrevia.Text = texto;
            _lblEstadoVistaPrevia.ForeColor = _avisoEsError ? Tema.Peligro : Tema.TextoSuave;
        }

        // Los precios estimados que cambian se resaltan: verde si suben, rojo si bajan.
        private void GrillaVistaPrevia_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0) return;
            string columna = _dgvVistaPrevia.Columns[e.ColumnIndex].Name;
            if (columna != "colNuevoCosto" && columna != "colNuevaVenta") return;

            var fila = _dgvVistaPrevia.Rows[e.RowIndex].DataBoundItem as FilaGrilla;
            if (fila == null) return;

            decimal? antes = columna == "colNuevoCosto" ? fila.Costo : fila.Venta;
            decimal? despues = columna == "colNuevoCosto" ? fila.NuevoCosto : fila.NuevaVenta;
            if (!antes.HasValue || !despues.HasValue || antes.Value == despues.Value) return;

            e.CellStyle.ForeColor = despues.Value > antes.Value ? Tema.Exito : Tema.Peligro;
            e.CellStyle.Font = Tema.Fuente(9f, true);
        }

        // No hay lugar para una columna de código: se ve al pasar el mouse (sirve para escribir "EXCEPTO CÓDIGOS").
        private void GrillaVistaPrevia_CellToolTipTextNeeded(object sender, DataGridViewCellToolTipTextNeededEventArgs e)
        {
            if (e.RowIndex < 0) return;
            var fila = _dgvVistaPrevia.Rows[e.RowIndex].DataBoundItem as FilaGrilla;
            if (fila != null)
                e.ToolTipText = fila.Nombre + "\r\nCódigo: " + (string.IsNullOrEmpty(fila.Codigo) ? "(sin código)" : fila.Codigo);
        }
    }
}
