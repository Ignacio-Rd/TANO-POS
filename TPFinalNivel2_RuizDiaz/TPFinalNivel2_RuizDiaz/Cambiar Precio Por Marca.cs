using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Dominio;
using Negocios;
using Negocio_;
using TPFinalNivel2_RuizDiaz.Infraestructura;

namespace TPFinalNivel2_RuizDiaz
{
    public partial class Cambiar_Precio_Por_Marca : Form
    {
        public enum ModoAumento { Marca, Categoria, Producto }

        private ModoAumento modoActual;

        //variable global
        int cantidadagregar;

        // true si se abrió desde el ingreso de mercadería; si no, la pantalla queda abierta después de aplicar.
        private bool _cerrarAlAplicar;
        private bool _seAplicaronCambios;

        // Constructor por defecto (Marca)
        public Cambiar_Precio_Por_Marca()
        {
            InitializeComponent();
            Diseno.Estilizador.Aplicar(this);
            ArmarVistaPrevia();
            modoActual = ModoAumento.Marca;
            this.Text = "Actualizar por Marca";
        }

        public Cambiar_Precio_Por_Marca(ModoAumento modo, string codigo, int cantidad)
        {
            InitializeComponent();
            Diseno.Estilizador.Aplicar(this);
            ArmarVistaPrevia();
            this.modoActual = modo;
            // Desde el ingreso de mercadería: al aplicar se cierra con OK, porque esa pantalla agrega el ítem a la compra.
            _cerrarAlAplicar = true;

            // 1. PRIMERO asignamos los valores a las variables globales
            this.cantidadagregar = cantidad;

            // 2. Configuramos la interfaz
            txtCodigoBarras.Visible = true;
            txtCodigoBarras.Text = codigo;
            this.Text = "Actualizar por Código de Barras";
            label1.Text = "Código Barras";
            BtnAceptar.Text = "APLICAR AUMENTO";

            // 3. Corregimos la visibilidad (Ponemos en TRUE para que se vea)
            lblStock.Visible = true;
            lblStockEntrante.Visible = true; // <--- Cambiado de false a true

            // 4. RECIÉN AHORA buscamos el producto (ahora cantidadagregar ya vale lo que recibiste)
            BuscarProductoPorCodigo();

            CbxMarca.Visible = false;
        }

        public Cambiar_Precio_Por_Marca(ModoAumento modo)
        {
            InitializeComponent();
            Diseno.Estilizador.Aplicar(this);
            ArmarVistaPrevia();
            this.modoActual = modo;

            if (modoActual == ModoAumento.Categoria)
            {
                this.Text = "Actualizar por Categoría";
                label1.Text = "Rubro";
            }
            else if (modoActual == ModoAumento.Marca)
            {
                this.Text = "Actualizar por Marca";   // antes quedaba el título del diseñador ("...por categoría")
            }
            else if (modoActual == ModoAumento.Producto)
            {
                this.Text = "Actualizar por Código de Barras";
                label1.Text = "Código Barras";

                // TRUCO VISUAL: Ocultamos el ComboBox y mostramos un TextBox
                CbxMarca.Visible = false;

            }
        }





        private void Cambiar_Precio_Por_Marca_Load(object sender, EventArgs e)
        {
            try
            {
                // Limpiamos cualquier rastro previo para evitar errores de binding
                CbxMarca.DataSource = null;
                lblPorcenOCifra.Text = "%";
                lblIngrese.Text = "INGRESE PORCENTAJE A SUMAR AL VALOR DE COSTO Y VENTA:";


                if (modoActual == ModoAumento.Categoria)
                {
                    CategoriaNegocio catNego = new CategoriaNegocio();
                    CbxMarca.ValueMember = "Id";
                    CbxMarca.DisplayMember = "Descripcion";
                    var rubros = catNego.listarCategoria();
                    rubros.Insert(0, new categoria { Id = 0, Descripcion = "— TODOS LOS RUBROS —" });
                    CbxMarca.DataSource = rubros;
                }
                else if (modoActual == ModoAumento.Marca)
                {
                    MarcasNegocio Marcanegocio = new MarcasNegocio();
                    CbxMarca.ValueMember = "Id";
                    CbxMarca.DisplayMember = "Descripcion";
                    CbxMarca.DataSource = Marcanegocio.listarmarca();
                }
                else if (modoActual == ModoAumento.Producto)
                {
                    // En modo producto no necesitamos el ComboBox cargado
                    label1.Visible = false;
                    CbxMarca.Visible = false; // Lo ocultamos
                    txtCodigoBarras.Visible = true;
                    label3.Visible = true;
                    



                    // Si no quieres crear el TextBox por código, puedes arrastrar uno 
                    // al diseño, llamarlo txtCodigoBarras y ponerlo como Visible = false 
                    // por defecto, y aquí ponerlo en true.
                }

                if (modoActual != ModoAumento.Producto)
                    CrearExcepciones();

                ConectarVistaPrevia();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al cargar datos: " + ex.Message);
            }
        }

        private void BtnAceptar_Click(object sender, EventArgs e)
        {
            if (!CampoValido()) return;

            try
            {
                var cbxselect = groupBox1.Controls.OfType<RadioButton>().FirstOrDefault(r => r.Checked);
                string tipo = cbxselect.Tag.ToString();
                // Se lee igual que se validó (con coma o punto); CampoValido ya garantizó que es un número.
                LectorNumerico.TryDecimal(TxtPorcentajeyocifra.Text, out decimal valor);

                // El mismo alcance que usa la lista "Productos a modificar": lo que se ve es lo que se cambia.
                AlcanceAjuste alcance = ArmarAlcance(out string faltante);

                // Si el filtro cambió y la lista todavía no se actualizó (se estaba escribiendo un código), los quitados
                // a mano eran de otra lista: se actualiza y se pide revisarla antes de aplicar.
                if (_exclusiones.SincronizarFiltro(alcance))
                {
                    CargarVistaPrevia();
                    MessageBox.Show("Cambiaste los filtros: la lista \"Productos a modificar\" se actualizó y los productos " +
                                    "que habías quitado volvieron. Revisala y volvé a aplicar.");
                    return;
                }
                if (alcance == null)
                {
                    MessageBox.Show(faltante);
                    return;
                }

                // Lo que se quitó con la X tampoco se modifica (en los tres modos).
                _exclusiones.AplicarA(alcance);

                var ajustes = new AjustePreciosNegocio();
                int cantidad = ajustes.VistaPrevia(alcance).Count;
                if (cantidad == 0)
                {
                    MessageBox.Show("No hay artículos para modificar con esos filtros. No se cambió nada.");
                    return;
                }

                // La confirmación dice qué se va a hacer, para que no se aplique a ciegas.
                string aQuien = modoActual == ModoAumento.Producto
                    ? "al producto con código " + txtCodigoBarras.Text.Trim()
                    : "a: " + CbxMarca.Text;
                string detalle = cbxselect.Text + "\r\nValor: " + TxtPorcentajeyocifra.Text.Trim() + "\r\nAplica " + aQuien +
                                 "\r\nArtículos que se modifican: " + cantidad +
                                 (alcance.IdsExcluidos.Count > 0 ? "\r\nQuitados de la lista (no se modifican): " + alcance.IdsExcluidos.Count : "") +
                                 "\r\n\r\nSe puede deshacer desde \"Último cambio de precios\".\r\n\r\n¿Aplicar los cambios?";
                if (MessageBox.Show(detalle, "Confirmar cambio de precios", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                                    MessageBoxDefaultButton.Button2) == DialogResult.No) return;

                int idAjuste = ajustes.Aplicar(alcance, valor, tipo);
                // Aplicado (o sin nada que aplicar): los quitados a mano eran para este cambio, no para el próximo.
                _exclusiones.Limpiar();
                if (idAjuste == 0)
                {
                    MessageBox.Show("No hay artículos para modificar con esos filtros. No se cambió nada.");
                    CargarVistaPrevia();
                    return;
                }

                ResumenAjuste resumen = ajustes.UltimoAjuste();
                if (_cerrarAlAplicar)
                {
                    this.DialogResult = DialogResult.OK;
                    using (var informe = new Auditoria.InformeCambioPreciosForm(resumen))
                        informe.ShowDialog(this);
                    this.Close();
                    return;
                }

                // Desde la pantalla de artículos queda abierta: la lista muestra los precios ya actualizados.
                // El valor se borra para que un segundo clic no repita el aumento sin querer.
                _seAplicaronCambios = true;
                using (var informe = new Auditoria.InformeCambioPreciosForm(resumen))
                    informe.ShowDialog(this);
                TxtPorcentajeyocifra.Clear();
                CargarVistaPrevia();
                TxtPorcentajeyocifra.Focus();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message);
            }
        }

        // Al cerrar, avisa que hubo cambios (como antes, cuando se cerraba sola al aplicar).
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!e.Cancel && _seAplicaronCambios)
                this.DialogResult = DialogResult.OK;
        }

        // Qué artículos toca el cambio según la pantalla: lo usan "Aplicar cambios" y la lista de la derecha.
        // Devuelve null (y qué falta) si todavía no se eligió un rubro/marca o no se escribió un código.
        private AlcanceAjuste ArmarAlcance(out string faltante)
        {
            faltante = null;
            var alcance = new AlcanceAjuste();

            if (modoActual == ModoAumento.Categoria)
            {
                var seleccionado = CbxMarca.SelectedItem as categoria;
                if (seleccionado == null)
                {
                    faltante = "Elegí un rubro de la lista.";
                    return null;
                }
                alcance.Tipo = "RUBRO";
                alcance.IdSeleccion = seleccionado.Id;
                alcance.Descripcion = seleccionado.Id == 0 ? "Todos los rubros" : "Rubro: " + seleccionado.Descripcion;
                var marcaEx = _cbxMarcaExcluida != null ? _cbxMarcaExcluida.SelectedItem as Marca : null;
                if (marcaEx != null && marcaEx.Id != 0)
                {
                    alcance.IdMarcaExcluida = marcaEx.Id;
                    alcance.MarcaExcluidaNombre = marcaEx.Descripcion;
                }
            }
            else if (modoActual == ModoAumento.Marca)
            {
                var seleccionado = CbxMarca.SelectedItem as Marca;
                if (seleccionado == null)
                {
                    faltante = "Elegí una marca de la lista.";
                    return null;
                }
                alcance.Tipo = "MARCA";
                alcance.IdSeleccion = seleccionado.Id;
                alcance.Descripcion = "Marca: " + seleccionado.Descripcion;
            }
            else // Producto
            {
                string codigo = txtCodigoBarras.Text.Trim();
                if (codigo.Length == 0)
                {
                    faltante = "Escribí o escaneá el código del producto.";
                    return null;
                }
                alcance.Tipo = "CODIGO";
                alcance.Codigo = codigo;
                alcance.Descripcion = "Producto: " + (string.IsNullOrEmpty(lblProducto.Text) ? codigo : lblProducto.Text);
            }

            if (modoActual != ModoAumento.Producto && _txtCodigosExcluidos != null)
                alcance.CodigosExcluidos = AlcanceAjuste.ParsearCodigos(_txtCodigosExcluidos.Text);

            return alcance;
        }

        // Controles de excepción (se arman por código para no tocar el diseñador).
        private ComboBox _cbxMarcaExcluida;
        private TextBox _txtCodigosExcluidos;

        private void CrearExcepciones()
        {
            // Debajo del valor, en la columna izquierda (la derecha es de la lista "Productos a modificar").
            int y = YExcepciones;
            int ancho = AnchoIzquierda - (XEntradaExcepciones - Margen);
            if (modoActual == ModoAumento.Categoria)
            {
                var lblMarca = new Label { Text = "EXCEPTO LA MARCA:", AutoSize = true, Location = new Point(Margen, y + 4) };
                _cbxMarcaExcluida = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(XEntradaExcepciones, y), Width = ancho, ValueMember = "Id", DisplayMember = "Descripcion" };
                var marcas = new MarcasNegocio().listarmarca();
                marcas.Insert(0, new Marca { Id = 0, Descripcion = "(ninguna)" });
                _cbxMarcaExcluida.DataSource = marcas;
                Controls.Add(lblMarca);
                Controls.Add(_cbxMarcaExcluida);
                y += 34;
            }

            var lblCod = new Label { Text = "EXCEPTO CÓDIGOS (separados por coma):", AutoSize = true, Location = new Point(Margen, y + 4) };
            _txtCodigosExcluidos = new TextBox { Location = new Point(XEntradaExcepciones, y), Width = ancho };
            Controls.Add(lblCod);
            Controls.Add(_txtCodigosExcluidos);
        }


        private bool CampoValido()
        {
            bool EsValido = true;

            errorProvider1.Clear();

            if (!LectorNumerico.TryDecimal(TxtPorcentajeyocifra.Text, out decimal cant) || Math.Abs(cant) > LectorNumerico.MontoMaximo)
            {
                errorProvider1.SetError(TxtPorcentajeyocifra, "Porcentaje O cifra invalidos");
                EsValido = false;


            }

            return EsValido;
        }


        private void BuscarProductoPorCodigo()
        {
            ArticuloNegocio negocio = new ArticuloNegocio();
            Articulos articulo = negocio.Obtener_Por_Codigo(txtCodigoBarras.Text, false).FirstOrDefault();

            if (articulo != null)
            {
                // Usamos el operador ternario para poner un texto por defecto si la propiedad es nula
                string nombre = !string.IsNullOrEmpty(articulo.Nombre) ? articulo.Nombre : "Sin Nombre";
                string descripcion = !string.IsNullOrEmpty(articulo.Descripcion) ? articulo.Descripcion : "Sin Descripción";

                lblProducto.Text = $"{nombre} - {descripcion}";
                lblStock.Text = $"{nombre}- {descripcion} - {cantidadagregar} ";
            }
        }

        private void txtCodigoBarras_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                // Bloqueamos el "beep" de Windows para cualquier caso de Enter
                e.Handled = true;
                e.SuppressKeyPress = true;

                try
                {
                    ArticuloNegocio negocio = new ArticuloNegocio();
                    Articulos articulo = negocio.Obtener_Por_Codigo(txtCodigoBarras.Text, false).FirstOrDefault();

                    if (articulo != null)
                    {
                        // Usamos el operador ternario para poner un texto por defecto si la propiedad es nula
                        string nombre = !string.IsNullOrEmpty(articulo.Nombre) ? articulo.Nombre : "Sin Nombre";
                        string descripcion = !string.IsNullOrEmpty(articulo.Descripcion) ? articulo.Descripcion : "Sin Descripción";

                        lblProducto.Text = $"{nombre} - {descripcion}";

                    }
                    else // Es lo mismo que if (articulo == null)
                    {
                        if (string.IsNullOrWhiteSpace(txtCodigoBarras.Text))
                        {
                            MessageBox.Show("ESCRIBA UN CÓDIGO");
                            return;
                        }

                        DialogResult resultado = MessageBox.Show("Artículo no encontrado, ¿le gustaría agregarlo?",
                            "Atención", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

                        if (resultado == DialogResult.Yes)
                        {
                            AltaArticulo alta = new AltaArticulo(txtCodigoBarras.Text);

                            // Solo entramos al IF si el usuario hizo clic en "Aceptar" y se guardó
                            if (alta.ShowDialog() == DialogResult.OK)
                            {

                                MessageBox.Show("El Articulo ha sido ingresado en éxito");

                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error: " + ex.Message);
                }

                // Enter (o el escáner, que manda Enter al final) actualiza la lista sin esperar.
                CargarVistaPrevia();
            }
            }

        private void RbtnPorcentajeCostoVenta_CheckedChanged(object sender, EventArgs e)
        {
            lblPorcenOCifra.Text = "%";
            lblIngrese.Text = "INGRESE PORCENTAJE A SUMAR AL VALOR DE COSTO Y VENTA:";
        }

        private void RbtnMontoFijo_CheckedChanged(object sender, EventArgs e)
        {
            lblPorcenOCifra.Text = "$";
            lblIngrese.Text = "INGRESE DINERO A SUMAR AL VALOR DE COSTO Y VENTA:";
        }

        private void RbtnPorcentajeSoloVenta_CheckedChanged(object sender, EventArgs e)
        {
            lblPorcenOCifra.Text = "%";
            lblIngrese.Text = "INGRESE PORCENTAJE A SUMAR SOLO AL VALOR VENTA:";
        }

        private void RbtnSumarSoloAVenta_CheckedChanged(object sender, EventArgs e)
        {
            lblPorcenOCifra.Text = "$";
            lblIngrese.Text = "INGRESE DINERO A SUMAR SOLO AL VALOR VENTA:";


        }

        private void RbtnPorcentajeSoloACosto_CheckedChanged(object sender, EventArgs e)
        {
            lblPorcenOCifra.Text = "%";
            lblIngrese.Text = "INGRESE PORCENTAJE A SUMAR SOLO AL VALOR COSTO:";



        }

        private void RbtnSumaSoloACosto_CheckedChanged(object sender, EventArgs e)
        {
            lblPorcenOCifra.Text = "$";
            lblIngrese.Text = "INGRESE DINERO A SUMAR AL VALOR COSTO:";

        }
    }

    }
               
            
        

