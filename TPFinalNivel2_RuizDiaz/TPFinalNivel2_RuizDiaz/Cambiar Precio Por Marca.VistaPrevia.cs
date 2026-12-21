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
        private const int AnchoIzquierda = 476;       // 500 antes de la columna X: la lista ganó ese ancho
        private const int YExcepciones = 392;
        private const int XEntradaExcepciones = 270;
        private const int EsperaAlEscribirMs = 300;

        private const string ColumnaQuitar = "colQuitar";
        private const string IconoQuitar = "\uE711";          // "Cancel" de Segoe MDL2 Assets (una X fina)

        private TarjetaPanel _panelVistaPrevia;
        private DataGridView _dgvVistaPrevia;
        private Label _lblEstadoVistaPrevia;
        private BotonPlano _btnDeshacerQuitado;
        private System.Windows.Forms.Timer _esperaVistaPrevia;

        // Lo que trae la base para el filtro de la pantalla (sin los quitados a mano: esos se sacan al dibujar,
        // así "Deshacer" devuelve el producto a su lugar sin volver a consultar).
        private List<FilaVistaPrevia> _filasVistaPrevia = new List<FilaVistaPrevia>();
        private readonly ExclusionesManuales _exclusiones = new ExclusionesManuales();

        // La consulta de la lista (las pruebas de la pantalla la reemplazan para no depender de la base).
        private Func<AlcanceAjuste, List<FilaVistaPrevia>> _buscarVistaPrevia = alcance => new AjustePreciosNegocio().VistaPrevia(alcance);
        private string _avisoVistaPrevia;          // "Elegí un rubro", "Buscando…", error: reemplaza al texto normal
        private bool _avisoEsError;
        private int _consultaVistaPrevia;          // descarta respuestas viejas si el usuario siguió escribiendo
        private bool _vistaPreviaConectada;

        // Una fila de la grilla: lo de hoy y lo que quedaría (null = sin valor válido o venta sin precio).
        private class FilaGrilla
        {
            public FilaVistaPrevia Origen { get; set; }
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

            // Abajo: el estado de la lista y, a la derecha, "Deshacer" (devuelve el último producto quitado con la X).
            var pie = new Panel { Name = "PieVistaPrevia", Dock = DockStyle.Bottom, Height = 34, BackColor = Color.Transparent };

            _btnDeshacerQuitado = new BotonPlano
            {
                Name = "BtnDeshacerQuitado",
                Text = "Deshacer",
                Atajo = "Ctrl+Z",
                Variante = VarianteBoton.Secundario,
                Font = Tema.Fuente(9f, true),
                Dock = DockStyle.Right,
                Width = 136,
                Radio = 6,
                Enabled = false
            };
            _btnDeshacerQuitado.Click += (s, e) => DeshacerQuitado();
            new ToolTip(components).SetToolTip(_btnDeshacerQuitado, "Devuelve a la lista el último producto quitado con la X.");

            _lblEstadoVistaPrevia = new Label
            {
                Name = "LblEstadoVistaPrevia",
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = Tema.Fuente(8.5f),
                ForeColor = Tema.TextoSuave,
                BackColor = Color.Transparent
            };

            pie.Controls.Add(_lblEstadoVistaPrevia);
            pie.Controls.Add(_btnDeshacerQuitado);
            _lblEstadoVistaPrevia.BringToFront();    // el botón se acomoda primero a la derecha, la etiqueta ocupa el resto

            _dgvVistaPrevia = CrearGrillaVistaPrevia();

            _panelVistaPrevia.Controls.Add(pie);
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
            grilla.Columns.Add(ColumnaQuitarDeLaLista());

            grilla.CellFormatting += GrillaVistaPrevia_CellFormatting;
            grilla.CellToolTipTextNeeded += GrillaVistaPrevia_CellToolTipTextNeeded;
            grilla.CellClick += GrillaVistaPrevia_CellClick;
            grilla.CellMouseEnter += (s, e) => grilla.Cursor = EsColumnaQuitar(e.ColumnIndex) && e.RowIndex >= 0 ? Cursors.Hand : Cursors.Default;
            grilla.MouseLeave += (s, e) => grilla.Cursor = Cursors.Default;
            return grilla;
        }

        // La X de cada fila: saca ese producto de la lista a modificar (no lo borra ni lo escribe en "EXCEPTO CÓDIGOS").
        // Angosta y sin relleno para que, con la barra vertical, no haga falta barra horizontal.
        internal const int AnchoColumnaQuitar = 26;

        private static DataGridViewTextBoxColumn ColumnaQuitarDeLaLista()
        {
            var columna = new DataGridViewTextBoxColumn
            {
                Name = ColumnaQuitar,
                HeaderText = "",
                ToolTipText = "Quitar de la lista",
                Width = AnchoColumnaQuitar,
                MinimumWidth = AnchoColumnaQuitar,
                Resizable = DataGridViewTriState.False,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                ReadOnly = true
            };
            columna.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            columna.DefaultCellStyle.Padding = Padding.Empty;
            columna.DefaultCellStyle.ForeColor = Tema.Peligro;
            columna.DefaultCellStyle.SelectionForeColor = Tema.Peligro;
            bool hayIconos = Tema.IconosDisponibles;
            columna.DefaultCellStyle.Font = hayIconos ? Tema.FuenteIconos(8f) : Tema.Fuente(9f, true);
            columna.DefaultCellStyle.NullValue = hayIconos ? IconoQuitar : "X";   // la celda no tiene dato: se ve la X
            return columna;
        }

        private bool EsColumnaQuitar(int indiceColumna)
        {
            return indiceColumna >= 0 && indiceColumna < _dgvVistaPrevia.Columns.Count &&
                   _dgvVistaPrevia.Columns[indiceColumna].Name == ColumnaQuitar;
        }

        private void GrillaVistaPrevia_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || !EsColumnaQuitar(e.ColumnIndex)) return;
            QuitarDeLaLista(e.RowIndex);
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
                // Otro rubro, marca, marca exceptuada, códigos exceptuados o código de producto: es otra lista,
                // los quitados a mano (y su "Deshacer") no corresponden más.
                _exclusiones.SincronizarFiltro(alcance);
                if (alcance == null)
                {
                    MostrarFilas(new List<FilaVistaPrevia>(), faltante, false);
                    return;
                }

                _avisoVistaPrevia = "Buscando productos…";
                _avisoEsError = false;
                PintarEstado();

                List<FilaVistaPrevia> filas = await Task.Run(() => _buscarVistaPrevia(alcance));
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

            List<FilaGrilla> filas = _exclusiones.Visibles(_filasVistaPrevia).Select(f =>
            {
                PreciosAjustados nuevos = estimar ? AjusteDePrecios.Calcular(tipo, valor, f.PrecioCosto, f.Precio) : null;
                return new FilaGrilla
                {
                    Origen = f,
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
            _btnDeshacerQuitado.Enabled = _exclusiones.PuedeDeshacer;
            PintarEstado(estimar);
        }

        // Saca de la lista el producto de esa fila (no lo borra de la base ni lo agrega a "EXCEPTO CÓDIGOS").
        private void QuitarDeLaLista(int indiceFila)
        {
            if (indiceFila < 0 || indiceFila >= _dgvVistaPrevia.RowCount) return;
            var fila = _dgvVistaPrevia.Rows[indiceFila].DataBoundItem as FilaGrilla;
            if (fila == null || !_exclusiones.Quitar(fila.Origen)) return;

            PintarVistaPrevia();

            // La que quedó en ese lugar queda elegida: con Supr se puede seguir quitando de a una.
            if (_dgvVistaPrevia.RowCount > 0 && _dgvVistaPrevia.Focused)
                ElegirFila(Math.Min(indiceFila, _dgvVistaPrevia.RowCount - 1));
        }

        // Devuelve a la lista el último producto quitado, en su lugar de siempre, y lo deja a la vista.
        private void DeshacerQuitado()
        {
            FilaVistaPrevia devuelto = _exclusiones.Deshacer();
            if (devuelto == null) return;

            PintarVistaPrevia();

            for (int i = 0; i < _dgvVistaPrevia.RowCount; i++)
            {
                var fila = _dgvVistaPrevia.Rows[i].DataBoundItem as FilaGrilla;
                if (fila != null && fila.Origen.Id == devuelto.Id)
                {
                    ElegirFila(i);
                    break;
                }
            }
        }

        private void ElegirFila(int indice)
        {
            DataGridViewRow fila = _dgvVistaPrevia.Rows[indice];
            _dgvVistaPrevia.CurrentCell = fila.Cells["colNombre"];
            fila.Selected = true;
            int visibles = Math.Max(1, _dgvVistaPrevia.DisplayedRowCount(false));
            int primera = _dgvVistaPrevia.FirstDisplayedScrollingRowIndex;
            if (primera >= 0 && (indice < primera || indice >= primera + visibles))
                _dgvVistaPrevia.FirstDisplayedScrollingRowIndex = Math.Max(0, indice - visibles / 2);
        }

        // Ctrl+Z (Deshacer) y Supr (quitar la fila elegida) cuando el foco está en el panel de la lista:
        // en los cuadros de texto de la izquierda Ctrl+Z sigue deshaciendo lo escrito, como siempre.
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_panelVistaPrevia != null && _panelVistaPrevia.ContainsFocus)
            {
                if (keyData == (Keys.Control | Keys.Z))
                {
                    DeshacerQuitado();
                    return true;
                }
                if (keyData == Keys.Delete && _dgvVistaPrevia.Focused && _dgvVistaPrevia.CurrentRow != null)
                {
                    QuitarDeLaLista(_dgvVistaPrevia.CurrentRow.Index);
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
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
            int quitados = _exclusiones.Cantidad;
            if (_avisoVistaPrevia != null)
                texto = _avisoVistaPrevia;
            else if (_filasVistaPrevia.Count == 0)
                texto = "Ningún producto cumple estos filtros: no se cambiaría nada.";
            else if (quitados > 0 && quitados >= _filasVistaPrevia.Count)
                texto = "Quitaste todos los productos: no se cambiaría nada.";
            else if (quitados > 0)
                texto = (quitados == 1 ? "1 producto quitado" : quitados + " productos quitados") + " de la lista: no se modifican.";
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
            if (fila == null) return;
            if (EsColumnaQuitar(e.ColumnIndex))
                e.ToolTipText = "Quitar \"" + fila.Nombre + "\" de la lista: no se le cambia el precio.\r\nCtrl+Z o \"Deshacer\" lo devuelve.";
            else
                e.ToolTipText = fila.Nombre + "\r\nCódigo: " + (string.IsNullOrEmpty(fila.Codigo) ? "(sin código)" : fila.Codigo);
        }
    }
}
