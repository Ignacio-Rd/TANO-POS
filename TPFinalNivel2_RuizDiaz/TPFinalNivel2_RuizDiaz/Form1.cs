using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Negocios;
using Negocio_;
using Negocio_.Calculos;
using Dominio;

namespace TPFinalNivel2_RuizDiaz
{
    public partial class Form1 : Form
    {
        private List<Dominio.Articulos> listaArticulos = new List<Dominio.Articulos>();

        private Button _btnVerTodos;
        private Button _btnUltimoCambio;
        private Label _lblFiltroCodigo;
        private TextBox _txtFiltroCodigo;

        public Form1()
        {
            InitializeComponent();
            CrearBotonVerTodos();
            CrearFiltroPorCodigo();
            Diseno.Estilizador.Aplicar(this);
            UbicarFiltros();
            ConfigurarEdicionEnGrilla();
        }

        // Dos filtros, uno debajo del otro: por código (arriba) y por nombre (el de siempre, que también busca por marca).
        private void CrearFiltroPorCodigo()
        {
            label1.Text = "Filtro por nombre:";

            _lblFiltroCodigo = new Label
            {
                Name = "LblFiltroCodigo",
                Text = "Filtro por código:",
                AutoSize = true,
                Font = label1.Font,
                ForeColor = label1.ForeColor
            };
            _txtFiltroCodigo = new TextBox
            {
                Name = "TxtFiltroCodigo",
                Font = txtFiltro.Font,
                Size = txtFiltro.Size,
                TabIndex = txtFiltro.TabIndex
            };
            _txtFiltroCodigo.TextChanged += (s, e) => AplicarFiltros();
            // Un lector de códigos de barras manda Enter al final: no tiene que sonar el "beep".
            _txtFiltroCodigo.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                    e.SuppressKeyPress = true;
            };

            Controls.Add(_lblFiltroCodigo);
            Controls.Add(_txtFiltroCodigo);
        }

        // Se acomoda después del Estilizador, porque cambia la tipografía (y con ella el ancho de las etiquetas).
        private void UbicarFiltros()
        {
            // Mismo aspecto que el filtro de siempre (el Estilizador le cambió la tipografía).
            _txtFiltroCodigo.Font = txtFiltro.Font;
            _lblFiltroCodigo.Font = label1.Font;

            int fila = Math.Max(txtFiltro.Height, label1.Height) + 8;
            int anchoEtiquetas = Math.Max(label1.PreferredWidth, _lblFiltroCodigo.PreferredWidth);
            int xTexto = label1.Left + anchoEtiquetas + 8;

            // Los cuadros terminan donde terminaba el filtro de siempre (o un poco más allá si las etiquetas los achican),
            // pero sin que el botón "VER TODOS" llegue a la etiqueta RUBRO.
            int derecha = Math.Max(txtFiltro.Right, xTexto + 240);
            derecha = Math.Min(derecha, label4.Left - 20 - _btnVerTodos.Width);
            int ancho = Math.Max(160, derecha - xTexto);

            txtFiltro.SetBounds(xTexto, txtFiltro.Top, ancho, txtFiltro.Height);
            _txtFiltroCodigo.SetBounds(xTexto, txtFiltro.Top - fila, ancho, txtFiltro.Height);

            label1.Top = txtFiltro.Top + (txtFiltro.Height - label1.Height) / 2;
            _lblFiltroCodigo.ForeColor = label1.ForeColor;
            _lblFiltroCodigo.Location = new Point(label1.Left, _txtFiltroCodigo.Top + (_txtFiltroCodigo.Height - label1.Height) / 2);

            _btnVerTodos.Location = new Point(txtFiltro.Right + 12, txtFiltro.Top);
            _btnUltimoCambio.Location = new Point(label1.Left, Math.Max(8, _txtFiltroCodigo.Top - fila));
        }

        // Botón que aparece al lado del filtro cuando la grilla no muestra la lista completa:
        // solo lo que se acaba de modificar, o el resultado de BUSCAR por marca o rubro.
        private void CrearBotonVerTodos()
        {
            _btnVerTodos = new Button
            {
                Name = "BtnVerTodos",
                Text = "VER TODOS",
                Visible = false,
                Size = new Size(120, txtFiltro.Height),
                Location = new Point(txtFiltro.Right + 12, txtFiltro.Top),
                TabIndex = 91
            };
            _btnVerTodos.Click += (s, e) => MostrarTodos();
            Controls.Add(_btnVerTodos);

            var btnUltimoCambio = _btnUltimoCambio = new Button
            {
                Name = "BtnUltimoCambioPrecios",
                Text = "ÚLTIMO CAMBIO DE PRECIOS",
                Size = new Size(230, txtFiltro.Height),
                // Arriba del filtro, en la zona libre de la izquierda: al costado del filtro se superponía con el combo de rubro.
                Location = new Point(label1.Left, txtFiltro.Top - txtFiltro.Height - 24),
                TabIndex = 92
            };
            btnUltimoCambio.Click += (s, e) => VerUltimoCambioDePrecios();
            Controls.Add(btnUltimoCambio);
        }

        // Informe del último cambio masivo; desde ahí también se puede deshacer.
        private void VerUltimoCambioDePrecios()
        {
            try
            {
                var ultimo = new Negocio_.AjustePreciosNegocio().UltimoAjuste();
                if (ultimo == null)
                {
                    MessageBox.Show("Todavía no se hizo ningún cambio masivo de precios.");
                    return;
                }
                AbrirYMostrarModificados(() =>
                {
                    using (var informe = new Auditoria.InformeCambioPreciosForm(ultimo))
                        informe.ShowDialog(this);
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message);
            }
        }

        private void MostrarTodos()
        {
            _btnVerTodos.Visible = false;
            _txtFiltroCodigo.Clear();
            txtFiltro.Clear();
            dgvArticulos.DataSource = listaArticulos;
            ocultarColumnas();
            dgvArticulos.ClearSelection();
        }

        // Resumen de lo que se ve de un artículo: si cambia cualquiera de estos datos, el artículo cuenta como modificado.
        private static string Clave(Dominio.Articulos a)
        {
            return string.Join("|", a.codigo, a.Nombre, a.Descripcion, a.Marca != null ? a.Marca.Descripcion : "",
                a.Categoria != null ? a.Categoria.Descripcion : "", a.Precio, a.PrecioCosto, a.Stock);
        }

        // Abre una pantalla que modifica artículos y, al volver, la grilla muestra solo los artículos que cambiaron
        // (en vez de recargar toda la lista). Si no cambió nada, queda la lista completa como siempre.
        private void AbrirYMostrarModificados(Action abrir)
        {
            Dictionary<int, string> antes = listaArticulos.ToDictionary(a => a.Id, Clave);

            abrir();
            cargar();

            List<Dominio.Articulos> modificados = listaArticulos
                .Where(a => !antes.ContainsKey(a.Id) || antes[a.Id] != Clave(a))
                .ToList();

            if (modificados.Count == 0)
            {
                _btnVerTodos.Visible = false;
                return;
            }

            dgvArticulos.DataSource = modificados;
            ocultarColumnas();
            dgvArticulos.ClearSelection();
            _btnVerTodos.Visible = true;
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            cargar();
            
          
        }

        private void dgvArticulos_SelectionChanged(object sender, EventArgs e)
        {
            if (dgvArticulos.CurrentRow != null)
            {
                Dominio.Articulos seleccionado = (Dominio.Articulos)dgvArticulos.CurrentRow.DataBoundItem;
                cargarImagen(seleccionado.URL);
            }
        }

        private void cargar()
        {

            ArticuloNegocio negocio = new ArticuloNegocio();
            MarcasNegocio marcasNegocio = new MarcasNegocio();
            CategoriaNegocio categoria = new CategoriaNegocio();
            listaArticulos = negocio.listar();
            dgvArticulos.DataSource = listaArticulos;
            ocultarColumnas();
            dgvArticulos.ClearSelection();
            cbxBuscarMarca.DataSource = marcasNegocio.listarmarca();
            cbxBuscarRubro.DataSource = categoria.listarCategoria();
            //pbxArticulos.Load(listaArticulos[0].URL);


        }

        private void ocultarColumnas()
        {

            dgvArticulos.Columns["URL"].Visible = false;
            dgvArticulos.Columns["Id"].Visible = false;
            dgvArticulos.Columns["metodoDePago"].Visible = false;

            // Precios siempre con 2 decimales (las búsquedas por marca/rubro los traían con 4).
            foreach (string columna in new[] { "Precio", "PrecioCosto" })
            {
                if (dgvArticulos.Columns.Contains(columna))
                    dgvArticulos.Columns[columna].DefaultCellStyle.Format = "N2";
            }
        }

        private void cargarImagen(string imagen)
        {
            try
            {

                pbxArticulos.Load(imagen);

            }
            catch (Exception ex)
            {

                pbxArticulos.Load("https://yaktribe.games/community/media/placeholder-jpg.84782/full");
            }
        }

        private void BtnAgregar_Click(object sender, EventArgs e)
        {
            AltaArticulo alta = new AltaArticulo();
            AbrirYMostrarModificados(() => alta.ShowDialog());
        }

        private void BtnModificar_Click(object sender, EventArgs e)
        {
            try
            {
                if (dgvArticulos.CurrentRow == null || dgvArticulos.Rows.Count == 0 || dgvArticulos.CurrentRow.IsNewRow)
                {
                    MessageBox.Show("No se encontró ningún artículo para modificar.", "Información", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }


                Dominio.Articulos seleccionado;

                seleccionado = (Dominio.Articulos)dgvArticulos.CurrentRow.DataBoundItem;

                AltaArticulo modificar = new AltaArticulo(seleccionado);

                AbrirYMostrarModificados(() => modificar.ShowDialog());
            }
            catch (Exception ex)
            {

                MessageBox.Show("Ocurrió un error al intentar modificar el artículo.\n\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }


        }

        private void BtnEliminar_Click(object sender, EventArgs e)
        {

            ArticuloNegocio negocio = new ArticuloNegocio();
            Dominio.Articulos seleccionado;

            try
            {
                if (dgvArticulos.CurrentRow == null || dgvArticulos.Rows.Count == 0 || dgvArticulos.CurrentRow.IsNewRow)
                {
                    MessageBox.Show("No se encontró ningún artículo para eliminar.", "Información", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }


                DialogResult respuesta = MessageBox.Show("De verdad queres eliminar ese articulo?", "eliminando", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);


                if (respuesta == DialogResult.Yes)
                {
                    seleccionado = (Dominio.Articulos)dgvArticulos.CurrentRow.DataBoundItem;

                    negocio.Eliminar(seleccionado.Id);

                    cargar();
                }



            }
            catch (Exception ex)
            {

                MessageBox.Show("Este articulo no se puede eliminar ya que hay ventas hechas de este articulo, si puede modificarlo o eliminar todas las ventas hechas de este articulo, puede afectar de mala manera su base de datos", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }



        private void txtFiltro_TextChanged(object sender, EventArgs e)
        {
            AplicarFiltros();
        }

        // Combina el filtro por código y el filtro por nombre (o marca). Sin filtros se ve la lista completa.
        private void AplicarFiltros()
        {
            if (_txtFiltroCodigo == null)
                return;

            _btnVerTodos.Visible = false;

            List<Dominio.Articulos> listafiltrada = FiltroArticulos.HayFiltro(_txtFiltroCodigo.Text, txtFiltro.Text)
                ? FiltroArticulos.Filtrar(listaArticulos, _txtFiltroCodigo.Text, txtFiltro.Text)
                : listaArticulos;

            dgvArticulos.DataSource = null;
            dgvArticulos.DataSource = listafiltrada;
            ocultarColumnas();
        }

    

        private void btnVerdetalles_Click(object sender, EventArgs e)
        {
            try
            {
                Articulos seleccionado = (Articulos)dgvArticulos.CurrentRow.DataBoundItem;
                VerDetalles ver = new VerDetalles(seleccionado);
                ver.ShowDialog();
            }
            catch (Exception ex)
            {

                MessageBox.Show("no seleccionó ningun producto");

            }

            

        }





        private void BtnPrecioRubro_Click(object sender, EventArgs e)
        {
            // Pasamos el Enum en modo Categoria
            // Usando el nombre del Formulario + el Enum
            Cambiar_Precio_Por_Marca formulario = new Cambiar_Precio_Por_Marca(Cambiar_Precio_Por_Marca.ModoAumento.Categoria);

            AbrirYMostrarModificados(() => formulario.ShowDialog());
        }

        private void BtnAumentarMarca_Click(object sender, EventArgs e)
        {
            // Pasamos el Enum en modo Marca
            // Usando el nombre del Formulario + el Enum
            Cambiar_Precio_Por_Marca formulario = new Cambiar_Precio_Por_Marca(Cambiar_Precio_Por_Marca.ModoAumento.Marca);
            AbrirYMostrarModificados(() => formulario.ShowDialog());
        }

        private bool ArticuloYaAgregado(string codigo)
        {


            foreach (DataGridViewRow fila in dgvArticulos.Rows )
            {
                if (fila.Cells["Codigo"].Value != null &&
                    fila.Cells["Codigo"].Value.ToString().Equals(codigo, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private void dgvArticulos_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {

        }

        private void BtnBuscarMarca_Click(object sender, EventArgs e)
        {
            MostrarBusqueda(new ArticuloNegocio().buscarmarca(cbxBuscarMarca.Text));
        }

        private void BtnBuscarRubro_Click(object sender, EventArgs e)
        {
            MostrarBusqueda(new ArticuloNegocio().buscarrubro(cbxBuscarRubro.Text));
        }

        // Resultado de BUSCAR por marca o rubro. Aparece "VER TODOS" para volver a la lista completa
        // (antes no había forma de volver sin cerrar la pantalla).
        // Los filtros de código y nombre se vacían: no se aplican a la búsqueda y quedaban escritos engañando.
        private void MostrarBusqueda(List<Articulos> encontrados)
        {
            _txtFiltroCodigo.Clear();     // dispara AplicarFiltros, que oculta "VER TODOS": por eso se muestra al final
            txtFiltro.Clear();

            dgvArticulos.DataSource = encontrados;
            ocultarColumnas();
            dgvArticulos.ClearSelection();
            _btnVerTodos.Visible = true;
        }

        private void BtnAumentarProducto_Click(object sender, EventArgs e)
        {
            Cambiar_Precio_Por_Marca formulario = new Cambiar_Precio_Por_Marca(Cambiar_Precio_Por_Marca.ModoAumento.Producto);
            AbrirYMostrarModificados(() => formulario.ShowDialog());
        }
    }


}

