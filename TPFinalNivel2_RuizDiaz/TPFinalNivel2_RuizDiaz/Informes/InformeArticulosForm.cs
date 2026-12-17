using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Dominio;
using Negocio_;
using TPFinalNivel2_RuizDiaz.Diseno;

namespace TPFinalNivel2_RuizDiaz.Informes
{
    // "Informe de artículos": los artículos vendidos en un período, ordenados por nombre, con las unidades vendidas de cada
    // uno (una fila por artículo) y el stock que le queda hoy. Abre con las últimas 24 horas (hasta este momento) y se puede
    // elegir otro rango de fecha y hora con "Desde" / "Hasta". Solo lectura.
    internal class InformeArticulosForm : Form
    {
        private const string FormatoFiltro = "dd/MM/yyyy  HH:mm";

        private readonly InformeArticulosNegocio _negocio = new InformeArticulosNegocio();
        private readonly DataGridView _grilla = new DataGridView();
        private readonly Label _lblTitulo = new Label();
        private readonly DateTimePicker _dtpDesde = new DateTimePicker();
        private readonly DateTimePicker _dtpHasta = new DateTimePicker();
        private readonly Label _lblPeriodo = new Label();

        // true: últimas 24 horas hasta el momento de cargar (F5 corre la ventana). false: el rango de Desde / Hasta.
        private bool _ultimas24 = true;
        private readonly Label _lblResumen = new Label();
        private readonly Button _btnImprimir = new Button();

        // Lo que está en pantalla: es lo que se imprime.
        private List<ArticuloVendido> _vendidos = new List<ArticuloVendido>();
        private DateTime _desde, _hasta;

        public InformeArticulosForm()
        {
            Text = "Informe de artículos";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(960, 540);
            MinimumSize = new Size(900, 440);
            BackColor = Tema.Fondo;
            Font = Tema.Fuente(10f);
            KeyPreview = true;

            _lblTitulo.Text = "Artículos vendidos en las últimas 24 horas";
            _lblTitulo.Font = Tema.Fuente(15f, true);
            _lblTitulo.ForeColor = Tema.Texto;
            _lblTitulo.AutoSize = false;
            _lblTitulo.Dock = DockStyle.Top;
            _lblTitulo.Height = 44;
            _lblTitulo.Padding = new Padding(16, 10, 0, 0);

            Panel filtro = ConstruirFiltroDeRango();

            _lblPeriodo.ForeColor = Tema.TextoSuave;
            _lblPeriodo.Font = Tema.Fuente(10f);
            _lblPeriodo.AutoSize = false;
            _lblPeriodo.Dock = DockStyle.Top;
            _lblPeriodo.Height = 28;
            _lblPeriodo.Padding = new Padding(16, 2, 0, 0);

            _grilla.Dock = DockStyle.Fill;
            _grilla.ReadOnly = true;
            _grilla.AllowUserToAddRows = false;
            _grilla.AllowUserToDeleteRows = false;
            _grilla.AllowUserToResizeRows = false;
            _grilla.AutoGenerateColumns = true;
            _grilla.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grilla.MultiSelect = false;
            _grilla.RowHeadersVisible = false;
            Tema.EstilizarGrilla(_grilla, 34, true);
            _grilla.CellFormatting += MarcarStockAgotado;

            _lblResumen.ForeColor = Tema.Texto;
            _lblResumen.Font = Tema.Fuente(10f, true);
            _lblResumen.AutoSize = false;
            _lblResumen.Dock = DockStyle.Fill;
            _lblResumen.TextAlign = ContentAlignment.MiddleLeft;
            _lblResumen.Padding = new Padding(4, 0, 0, 0);

            var btnActualizar = new Button { Text = "ACTUALIZAR (F5)", Size = new Size(160, 36) };
            btnActualizar.Click += (s, e) => Cargar();
            var btnCerrar = new Button { Text = "CERRAR (Esc)", Size = new Size(140, 36) };
            btnCerrar.Click += (s, e) => Close();
            _btnImprimir.Text = "IMPRIMIR (Ctrl+P)";
            _btnImprimir.Size = new Size(170, 36);
            _btnImprimir.Enabled = false;
            _btnImprimir.Click += (s, e) => Imprimir();

            var botones = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false
            };
            botones.Controls.Add(btnCerrar);
            botones.Controls.Add(btnActualizar);
            botones.Controls.Add(_btnImprimir);

            var pie = new Panel { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(12, 8, 12, 0) };
            pie.Controls.Add(_lblResumen);
            pie.Controls.Add(botones);

            Controls.Add(_grilla);
            Controls.Add(_lblPeriodo);
            Controls.Add(filtro);
            Controls.Add(_lblTitulo);
            Controls.Add(pie);

            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.F5)
                {
                    e.Handled = true;
                    Cargar();
                }
                else if (e.KeyData == (Keys.Control | Keys.P))
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    Imprimir();
                }
            };
            Load += (s, e) => Cargar();
            Diseno.Estilizador.Aplicar(this);
        }

        // Fila "Desde [fecha y hora]  Hasta [fecha y hora]  BUSCAR  ÚLTIMAS 24 HS". Enter busca.
        private Panel ConstruirFiltroDeRango()
        {
            var barra = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 48,
                Padding = new Padding(12, 6, 12, 0),
                WrapContents = false
            };

            foreach (DateTimePicker selector in new[] { _dtpDesde, _dtpHasta })
            {
                selector.Format = DateTimePickerFormat.Custom;
                selector.CustomFormat = FormatoFiltro;
                selector.Width = 190;
                selector.Margin = new Padding(0, 4, 18, 0);
            }

            var btnBuscar = new Button { Text = "BUSCAR (Enter)", Size = new Size(150, 34), Margin = new Padding(0, 1, 10, 0) };
            btnBuscar.Click += (s, e) => BuscarRango();
            var btnUltimas24 = new Button { Text = "ÚLTIMAS 24 HS", Size = new Size(150, 34), Margin = new Padding(0, 1, 0, 0) };
            btnUltimas24.Click += (s, e) => VerUltimas24Horas();

            barra.Controls.Add(EtiquetaDeFiltro("Desde:"));
            barra.Controls.Add(_dtpDesde);
            barra.Controls.Add(EtiquetaDeFiltro("Hasta:"));
            barra.Controls.Add(_dtpHasta);
            barra.Controls.Add(btnBuscar);
            barra.Controls.Add(btnUltimas24);

            AcceptButton = btnBuscar;
            return barra;
        }

        private static Label EtiquetaDeFiltro(string texto)
        {
            return new Label
            {
                Text = texto,
                AutoSize = true,
                Font = Tema.Fuente(10f, true),
                ForeColor = Tema.Texto,
                Margin = new Padding(4, 8, 6, 0)
            };
        }

        private void BuscarRango()
        {
            DateTime desde = AlMinuto(_dtpDesde.Value);
            DateTime hasta = AlMinuto(_dtpHasta.Value);
            if (desde > hasta)
            {
                MessageBox.Show("La fecha y hora \"Desde\" no puede ser posterior a \"Hasta\".", "Rango inválido",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _dtpDesde.Focus();
                return;
            }

            _ultimas24 = false;
            Cargar();
        }

        private void VerUltimas24Horas()
        {
            _ultimas24 = true;
            Cargar();
        }

        private static DateTime AlMinuto(DateTime fecha)
        {
            return new DateTime(fecha.Year, fecha.Month, fecha.Day, fecha.Hour, fecha.Minute, 0);
        }

        private void Cargar()
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                DateTime desde, hasta;
                List<ArticuloVendido> vendidos;

                if (_ultimas24)
                {
                    DateTime ahora = DateTime.Now;
                    vendidos = _negocio.ListarVendidosUltimas24Horas();
                    desde = ahora.AddHours(-24);
                    hasta = ahora;
                    _dtpDesde.Value = AlMinuto(desde);
                    _dtpHasta.Value = AlMinuto(hasta);
                }
                else
                {
                    // "Hasta" incluye todo ese minuto (como "Ventas por producto").
                    desde = AlMinuto(_dtpDesde.Value);
                    hasta = AlMinuto(_dtpHasta.Value).AddSeconds(59);
                    vendidos = _negocio.ListarVendidos(desde, hasta);
                }

                _grilla.DataSource = null;
                _grilla.DataSource = vendidos;
                ArmarColumnas();

                _vendidos = vendidos;
                _desde = desde;
                _hasta = hasta;
                _btnImprimir.Enabled = vendidos.Count > 0;

                _lblTitulo.Text = _ultimas24 ? "Artículos vendidos en las últimas 24 horas" : "Artículos vendidos en el rango elegido";
                _lblPeriodo.Text = "Desde el " + desde.ToString("dd/MM/yyyy HH:mm") +
                                   " hasta el " + hasta.ToString("dd/MM/yyyy HH:mm") +
                                   ". Incluye las ventas fiadas. Ordenado por nombre.";

                int unidades = vendidos.Sum(a => a.CantidadVendida);
                _lblResumen.Text = vendidos.Count == 0
                    ? (_ultimas24 ? "No se vendió ningún artículo en las últimas 24 horas." : "No se vendió ningún artículo en ese rango.")
                    : (vendidos.Count == 1 ? "1 artículo" : vendidos.Count + " artículos distintos") + "  ·  " +
                      (unidades == 1 ? "1 unidad vendida" : unidades + " unidades vendidas");
            }
            catch (Exception ex)
            {
                RegistroErrores.Registrar(ex, "Informe de artículos");
                MessageBox.Show("No se pudo armar el informe: " + ex.Message, "Informe de artículos",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        // Vista previa en hoja A4 (como el cierre de caja); desde ahí se manda a la impresora.
        // Usa la impresora configurada en el sistema (Ctrl+P en el inicio) y, si no hay o no existe, la predeterminada de Windows.
        private void Imprimir()
        {
            if (_vendidos.Count == 0)
            {
                MessageBox.Show("No hay artículos vendidos para imprimir.", "Informe de artículos",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                string impresora = null;
                try { impresora = new ImpresionNeogcio().ObtenerImpresora(); }
                catch (Exception ex) { RegistroErrores.Registrar(ex, "Informe de artículos: leer impresora configurada"); }

                var impresion = new ImpresionInformeArticulos(_vendidos, _desde, _hasta, DateTime.Now);
                using (var documento = impresion.CrearDocumento(impresora))
                using (var vista = new PrintPreviewDialog
                {
                    Document = documento,
                    Text = "Informe de artículos - vista previa",
                    WindowState = FormWindowState.Maximized,
                    UseAntiAlias = true
                })
                {
                    vista.ShowDialog(this);
                }
            }
            catch (Exception ex)
            {
                RegistroErrores.Registrar(ex, "Imprimir informe de artículos");
                MessageBox.Show("No se pudo imprimir: " + ex.Message, "Informe de artículos",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ArmarColumnas()
        {
            Titulo("Codigo", 150, DataGridViewContentAlignment.MiddleLeft);
            Titulo("Nombre", 230, DataGridViewContentAlignment.MiddleLeft);
            Titulo("Descripcion", 260, DataGridViewContentAlignment.MiddleLeft);
            Titulo("CantidadVendida", 140, DataGridViewContentAlignment.MiddleRight);
            Titulo("StockActual", 120, DataGridViewContentAlignment.MiddleRight);

            // La descripción ocupa el espacio que sobra, así la grilla llena la ventana en cualquier tamaño.
            DataGridViewColumn descripcion = _grilla.Columns["Descripcion"];
            if (descripcion != null)
            {
                descripcion.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                descripcion.MinimumWidth = 160;
            }
        }

        // Los encabezados salen de los [DisplayName] de ArticuloVendido; acá van el ancho y la alineación.
        private void Titulo(string columna, int ancho, DataGridViewContentAlignment alineacion)
        {
            DataGridViewColumn c = _grilla.Columns[columna];
            if (c == null)
                return;

            c.Width = ancho;
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            c.DefaultCellStyle.Alignment = alineacion;
            c.HeaderCell.Style.Alignment = alineacion;
        }

        // Stock en cero o negativo (se vendió sin stock cargado): se marca para que se vea que hay que reponer.
        private void MarcarStockAgotado(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || _grilla.Columns[e.ColumnIndex].Name != "StockActual" || !(e.Value is int))
                return;

            if ((int)e.Value <= 0)
            {
                e.CellStyle.ForeColor = Tema.Peligro;
                e.CellStyle.Font = Tema.Fuente(10f, true);
            }
        }
    }
}
