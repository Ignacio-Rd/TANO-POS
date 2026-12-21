using System;
using System.Drawing;
using System.Media;
using System.Windows.Forms;
using Dominio;
using Negocio_;
using Negocios;
using TPFinalNivel2_RuizDiaz.Diseno;
using TPFinalNivel2_RuizDiaz.Infraestructura;

namespace TPFinalNivel2_RuizDiaz
{
    // Edición directa en la grilla de Artículos: Precio Costo, Precio Venta y Stock se cambian con doble Enter
    // (el primero entra a editar con el texto seleccionado, el segundo guarda y se queda en la misma celda); también
    // escribiendo directamente, con doble clic o F2. Salir de la celda también guarda; Esc cancela. Las flechas solo
    // se mueven. El resto de las columnas es de solo lectura y el botón Modificar sigue funcionando igual.
    //
    // Recorrido de una edición (la grilla nunca lanza excepciones ni muestra su cuadro de error propio):
    //   CellBeginEdit   -> solo en las 3 columnas editables; se guarda el valor original.
    //   CellValidating  -> se interpreta lo escrito con LectorNumerico (punto o coma decimal); nunca se cancela.
    //   CellParsing     -> si lo escrito no es válido, a la celda vuelve el valor original (así no hay DataError).
    //   CellEndEdit     -> si es válido y cambió, se guarda SOLO esa columna. Si falla, se revierte y se avisa.
    // Los avisos con cuadro se muestran después de terminar la edición (BeginInvoke): un MessageBox dentro de los
    // eventos de la grilla le roba el foco y vuelve a disparar la validación.
    public partial class Form1
    {
        private static readonly Color FondoGuardado = Tema.Hex("#DCFCE7");   // verde claro
        private static readonly Color FondoError = Tema.Hex("#FEE2E2");      // rojo claro

        private sealed class EdicionEnCurso
        {
            public DataGridViewCell Celda;
            public Articulos Articulo;
            public CampoEdicionRapida Campo;
            public decimal ValorOriginal;
            public ValidacionCeldaArticulo Validacion;
        }

        private EdicionEnCurso _edicion;
        // Mientras se guarda o se revierte una celda no se empieza otra edición (evita reentradas entre eventos).
        private bool _procesandoEdicion;

        private void ConfigurarEdicionEnGrilla()
        {
            dgvArticulos.ReadOnly = false;
            dgvArticulos.AllowUserToAddRows = false;
            dgvArticulos.AllowUserToDeleteRows = false;
            dgvArticulos.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
            dgvArticulos.ShowCellErrors = true;

            // Cada "DataSource = ..." regenera las columnas: se vuelven a marcar cuáles se editan.
            dgvArticulos.DataBindingComplete += (s, e) => ConfigurarColumnasEditables();
            dgvArticulos.CellBeginEdit += DgvArticulos_CellBeginEdit;
            dgvArticulos.CellValidating += DgvArticulos_CellValidating;
            dgvArticulos.CellParsing += DgvArticulos_CellParsing;
            dgvArticulos.CellEndEdit += DgvArticulos_CellEndEdit;
            dgvArticulos.DataError += DgvArticulos_DataError;
            dgvArticulos.CellFormatting += DgvArticulos_CellFormatting;
            dgvArticulos.CurrentCellChanged += DgvArticulos_CurrentCellChanged;
            CrearLineaDeAvisos();
        }

        // Teclado de la grilla (se resuelve acá, antes que la grilla y que el CancelButton de la ventana):
        //   flechas        -> se mueven por la grilla, sin editar (comportamiento normal de la grilla).
        //   Enter          -> en Precio Costo / Precio Venta / Stock: entra a editar con el texto seleccionado.
        //   Enter (de nuevo) -> confirma y guarda, y se queda en la MISMA celda (no baja a la fila siguiente).
        //   Esc            -> cancela SOLO la celda, sin guardar. Sin esto, el CancelButton que agrega el Estilizador
        //                     cerraba la ventana y, al perder el foco, la celda se confirmaba y se guardaba. Un segundo Esc cierra.
        // En las columnas de solo lectura Enter hace lo de siempre.
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && dgvArticulos.IsCurrentCellInEditMode)
            {
                CancelarEdicionEnCurso();
                return true;
            }

            if (keyData == Keys.Enter && dgvArticulos.ContainsFocus && !_procesandoEdicion)
            {
                switch (EdicionRapidaArticulo.DecidirEnter(dgvArticulos.IsCurrentCellInEditMode, CeldaActualEditable(), EsRepeticion(msg)))
                {
                    case AccionEnter.EmpezarEdicion:
                        dgvArticulos.BeginEdit(true);
                        return true;
                    case AccionEnter.ConfirmarEdicion:
                        // EndEdit dispara la validación y el guardado (CellValidating -> CellParsing -> CellEndEdit).
                        // Como el Enter no llega a la grilla, la celda actual no se mueve.
                        dgvArticulos.EndEdit();
                        return true;
                    case AccionEnter.Ignorar:
                        return true;
                }
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        // Windows marca con el bit 30 del lParam una tecla que ya estaba apretada (autorepetición).
        private static bool EsRepeticion(Message msg)
        {
            const int WM_KEYDOWN = 0x0100;
            return msg.Msg == WM_KEYDOWN && (msg.LParam.ToInt64() & 0x40000000L) != 0;
        }

        private bool CeldaActualEditable()
        {
            DataGridViewCell celda = dgvArticulos.CurrentCell;
            if (celda == null || celda.RowIndex < 0 || celda.ReadOnly)
                return false;

            CampoEdicionRapida campo;
            Articulos articulo = dgvArticulos.Rows[celda.RowIndex].DataBoundItem as Articulos;
            return articulo != null && articulo.Id > 0 &&
                   EdicionRapidaArticulo.TryCampoDeColumna(dgvArticulos.Columns[celda.ColumnIndex].DataPropertyName, out campo);
        }

        private void CancelarEdicionEnCurso()
        {
            // Primero se olvida la edición: así ni CellValidating ni CellEndEdit intentan guardar nada.
            EdicionEnCurso edicion = _edicion;
            _edicion = null;
            dgvArticulos.CancelEdit();
            dgvArticulos.EndEdit();

            if (edicion != null)
                MostrarAviso("Edición cancelada: el " + ReglasEdicionRapida.Nombre(edicion.Campo) + " sigue en " +
                             EdicionRapidaArticulo.Mostrar(edicion.Campo, edicion.ValorOriginal) + ".", Tema.TextoSuave);
        }

        // ---------- Celda activa y línea de avisos ----------

        private static readonly Color FondoCeldaActual = Tema.Hex("#93C5FD");   // azul más fuerte que la fila seleccionada
        private Label _lblAvisoEdicion;

        // Con la fila entera seleccionada no se ve en qué columna está parado el cursor: la celda actual se pinta más fuerte.
        private void DgvArticulos_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            DataGridViewCell actual = dgvArticulos.CurrentCell;
            if (actual == null || e.RowIndex != actual.RowIndex || e.ColumnIndex != actual.ColumnIndex)
                return;

            // Si la celda está mostrando el verde de "guardado" o el rojo de "error", se respeta ese color.
            DataGridViewCell celda = dgvArticulos[e.ColumnIndex, e.RowIndex];
            if (celda.HasStyle && !celda.Style.BackColor.IsEmpty)
                return;

            e.CellStyle.BackColor = FondoCeldaActual;
            e.CellStyle.SelectionBackColor = FondoCeldaActual;
            e.CellStyle.SelectionForeColor = Tema.Texto;
        }

        private void DgvArticulos_CurrentCellChanged(object sender, EventArgs e)
        {
            dgvArticulos.Invalidate();
            if (dgvArticulos.IsCurrentCellInEditMode || _procesandoEdicion)
                return;

            CampoEdicionRapida campo;
            DataGridViewCell celda = dgvArticulos.CurrentCell;
            if (celda != null && CeldaActualEditable() &&
                EdicionRapidaArticulo.TryCampoDeColumna(dgvArticulos.Columns[celda.ColumnIndex].DataPropertyName, out campo))
                MostrarPista("Enter para cambiar el " + ReglasEdicionRapida.Nombre(campo) + ".", respetarResultado: true);
        }

        private void CrearLineaDeAvisos()
        {
            _lblAvisoEdicion = new Label
            {
                Name = "LblAvisoEdicion",
                AutoSize = false,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = dgvArticulos.DefaultCellStyle.Font ?? Font,
                ForeColor = Tema.TextoSuave,
                Text = "Precio Costo, Precio Venta y Stock se cambian acá mismo: Enter para editar, Enter para guardar, Esc para cancelar."
            };
            // Debajo del recuadro ACCIONES, a lo ancho de la grilla.
            _lblAvisoEdicion.SetBounds(groupBox2.Left + 6, groupBox2.Bottom + 6, Math.Max(400, dgvArticulos.Right - groupBox2.Left - 6), 30);
            Controls.Add(_lblAvisoEdicion);
        }

        // Resultado de una edición (guardado, sin cambios, inválido, cancelado) en la línea de abajo: no interrumpe con un cuadro.
        private DateTime _ultimoResultado = DateTime.MinValue;

        private void MostrarAviso(string texto, Color color)
        {
            _ultimoResultado = DateTime.Now;
            EscribirAviso(texto, color);
        }

        // Ayuda de teclado. Al moverse por la grilla no tapa un resultado que se acaba de mostrar.
        private void MostrarPista(string texto, bool respetarResultado)
        {
            if (respetarResultado && (DateTime.Now - _ultimoResultado).TotalSeconds < 4)
                return;
            EscribirAviso(texto, Tema.TextoSuave);
        }

        private void EscribirAviso(string texto, Color color)
        {
            if (_lblAvisoEdicion == null || _lblAvisoEdicion.IsDisposed)
                return;
            _lblAvisoEdicion.ForeColor = color;
            _lblAvisoEdicion.Text = texto;
        }

        // Para las pruebas: el texto que ve el usuario en la línea de avisos.
        internal string TextoAvisoEdicion
        {
            get { return _lblAvisoEdicion == null ? "" : _lblAvisoEdicion.Text; }
        }

        private void ConfigurarColumnasEditables()
        {
            foreach (DataGridViewColumn columna in dgvArticulos.Columns)
            {
                CampoEdicionRapida campo;
                bool editable = EdicionRapidaArticulo.TryCampoDeColumna(columna.DataPropertyName, out campo);
                columna.ReadOnly = !editable;
                columna.ToolTipText = editable
                    ? "Se puede cambiar acá mismo: Enter para editar, Enter para guardar, Esc para cancelar."
                    : "";
            }
        }

        private void DgvArticulos_CellBeginEdit(object sender, DataGridViewCellCancelEventArgs e)
        {
            _edicion = null;
            if (_procesandoEdicion || e.RowIndex < 0 || e.ColumnIndex < 0)
            {
                e.Cancel = true;
                return;
            }

            CampoEdicionRapida campo;
            Articulos articulo = dgvArticulos.Rows[e.RowIndex].DataBoundItem as Articulos;
            if (!EdicionRapidaArticulo.TryCampoDeColumna(dgvArticulos.Columns[e.ColumnIndex].DataPropertyName, out campo) ||
                articulo == null || articulo.Id <= 0)
            {
                e.Cancel = true;
                return;
            }

            DataGridViewCell celda = dgvArticulos[e.ColumnIndex, e.RowIndex];
            celda.ErrorText = "";
            _edicion = new EdicionEnCurso
            {
                Celda = celda,
                Articulo = articulo,
                Campo = campo,
                ValorOriginal = EdicionRapidaArticulo.ValorDe(articulo, campo)
            };
            MostrarPista("Editando el " + ReglasEdicionRapida.Nombre(campo) + " de \"" + articulo.Nombre +
                         "\": Enter guarda, Esc cancela.", respetarResultado: false);
        }

        private bool EsLaCeldaEnEdicion(int fila, int columna)
        {
            return _edicion != null && _edicion.Celda.RowIndex == fila && _edicion.Celda.ColumnIndex == columna;
        }

        private void DgvArticulos_CellValidating(object sender, DataGridViewCellValidatingEventArgs e)
        {
            // Esta validación corre también al pasar de una celda a otra sin editar: solo interesa la que se está editando.
            if (_procesandoEdicion || !dgvArticulos.IsCurrentCellInEditMode || !EsLaCeldaEnEdicion(e.RowIndex, e.ColumnIndex))
                return;

            // No se cancela nunca (eso dejaría al usuario atrapado en la celda): si no es válido, se revierte en CellParsing.
            _edicion.Validacion = EdicionRapidaArticulo.Validar(_edicion.Campo, Convert.ToString(e.FormattedValue), _edicion.ValorOriginal);
        }

        private void DgvArticulos_CellParsing(object sender, DataGridViewCellParsingEventArgs e)
        {
            if (!EsLaCeldaEnEdicion(e.RowIndex, e.ColumnIndex))
                return;

            if (_edicion.Validacion == null)
                _edicion.Validacion = EdicionRapidaArticulo.Validar(_edicion.Campo, Convert.ToString(e.Value), _edicion.ValorOriginal);

            // Se interpreta acá (y no con la cultura de Windows) para que "10.50" no se lea como 1050.
            decimal valor = _edicion.Validacion.EsValida ? _edicion.Validacion.Valor : _edicion.ValorOriginal;
            e.Value = _edicion.Campo == CampoEdicionRapida.Stock ? (object)(int)valor : valor;
            e.ParsingApplied = true;
        }

        private void DgvArticulos_CellEndEdit(object sender, DataGridViewCellEventArgs e)
        {
            EdicionEnCurso edicion = _edicion;
            _edicion = null;

            // Esc ya dejó _edicion en null (CancelarEdicionEnCurso): no hay nada que hacer.
            if (edicion == null || _procesandoEdicion)
                return;

            // Se confirmó sin haber tocado el texto: la grilla ni siquiera valida (la celda no está "sucia"). Sin cambios.
            if (edicion.Validacion == null)
            {
                MostrarAviso("Sin cambios: el " + ReglasEdicionRapida.Nombre(edicion.Campo) + " sigue en " +
                             EdicionRapidaArticulo.Mostrar(edicion.Campo, edicion.ValorOriginal) + ". No se guardó nada.", Tema.TextoSuave);
                return;
            }

            if (!edicion.Validacion.EsValida)
            {
                // La celda ya volvió a su valor (CellParsing); se marca para que se vea por qué.
                EdicionRapidaArticulo.Asignar(edicion.Articulo, edicion.Campo, edicion.ValorOriginal);
                MarcarError(edicion.Celda, edicion.Validacion.Mensaje + " Se dejó el valor anterior.");
                SystemSounds.Exclamation.Play();
                return;
            }

            if (!edicion.Validacion.HayCambio)
            {
                // Mismo valor: no se toca la base (y se deja exactamente el valor que tenía, sin redondeos).
                EdicionRapidaArticulo.Asignar(edicion.Articulo, edicion.Campo, edicion.ValorOriginal);
                dgvArticulos.InvalidateCell(edicion.Celda);
                MostrarAviso("Sin cambios: el " + ReglasEdicionRapida.Nombre(edicion.Campo) + " sigue en " +
                             EdicionRapidaArticulo.Mostrar(edicion.Campo, edicion.ValorOriginal) + ". No se guardó nada.", Tema.TextoSuave);
                return;
            }

            GuardarEdicion(edicion);
        }

        private void GuardarEdicion(EdicionEnCurso edicion)
        {
            Articulos articulo = edicion.Articulo;
            CampoEdicionRapida campo = edicion.Campo;
            decimal nuevo = edicion.Validacion.Valor;
            string nombreCampo = ReglasEdicionRapida.Nombre(campo);

            _procesandoEdicion = true;
            Cursor cursorAnterior = Cursor.Current;
            Cursor.Current = Cursors.WaitCursor;
            try
            {
                ArticuloNegocio negocio = new ArticuloNegocio();
                ResultadoEdicionRapida resultado;
                switch (campo)
                {
                    case CampoEdicionRapida.PrecioCosto:
                        resultado = negocio.ActualizarPrecioCosto(articulo.Id, edicion.ValorOriginal, nuevo);
                        break;
                    case CampoEdicionRapida.PrecioVenta:
                        resultado = negocio.ActualizarPrecioVenta(articulo.Id, edicion.ValorOriginal, nuevo);
                        break;
                    default:
                        resultado = negocio.ActualizarStock(articulo.Id, (int)edicion.ValorOriginal, (int)nuevo);
                        break;
                }

                switch (resultado.Estado)
                {
                    case EstadoEdicionRapida.Guardado:
                        AsignarEnGrillaYLista(articulo, campo, resultado.ValorActual);
                        edicion.Celda.ErrorText = "";
                        Resaltar(edicion.Celda, FondoGuardado);
                        MostrarAviso("Guardado: " + nombreCampo + " de \"" + articulo.Nombre + "\" = " +
                                     EdicionRapidaArticulo.Mostrar(campo, resultado.ValorActual) + ".", Tema.Exito);
                        break;

                    case EstadoEdicionRapida.SinCambios:
                        AsignarEnGrillaYLista(articulo, campo, resultado.ValorActual);
                        MostrarAviso("Sin cambios: el " + nombreCampo + " ya era " +
                                     EdicionRapidaArticulo.Mostrar(campo, resultado.ValorActual) + ".", Tema.TextoSuave);
                        break;

                    case EstadoEdicionRapida.CambiadoEnOtraPantalla:
                        // No se pisó nada: la celda pasa a mostrar lo que hay ahora en la base.
                        AsignarEnGrillaYLista(articulo, campo, resultado.ValorActual);
                        string actual = EdicionRapidaArticulo.Mostrar(campo, resultado.ValorActual);
                        MarcarError(edicion.Celda, "No se guardó: el " + nombreCampo + " había cambiado (ahora es " + actual + ").");
                        Avisar("El " + nombreCampo + " de \"" + articulo.Nombre + "\" cambió mientras tenías esta pantalla abierta " +
                               "(por una venta o desde otra pantalla). Ahora es " + actual + ".\n\n" +
                               "No se guardó el valor que escribiste (" + EdicionRapidaArticulo.Mostrar(campo, nuevo) + ") para no pisar ese cambio. " +
                               "Si corresponde, volvé a escribirlo.", MessageBoxIcon.Warning);
                        break;

                    case EstadoEdicionRapida.NoExiste:
                        EdicionRapidaArticulo.Asignar(articulo, campo, edicion.ValorOriginal);
                        MarcarError(edicion.Celda, "No se guardó: el artículo ya no existe.");
                        Avisar("El artículo \"" + articulo.Nombre + "\" ya no existe (se eliminó desde otra pantalla). " +
                               "No se guardó ningún cambio.", MessageBoxIcon.Warning);
                        break;
                }
            }
            catch (Exception ex)
            {
                // Error de SQL o de conexión: en la base no quedó nada a medias (la transacción se deshizo). Se revierte la celda.
                EdicionRapidaArticulo.Asignar(articulo, campo, edicion.ValorOriginal);
                MarcarError(edicion.Celda, "No se pudo guardar el " + nombreCampo + ". Se dejó el valor anterior.");
                RegistroErrores.Registrar(ex, "Edición en la grilla de Artículos (" + nombreCampo + ", Id " + articulo.Id + ")");
                Avisar("No se pudo guardar el " + nombreCampo + " de \"" + articulo.Nombre + "\". " +
                       "Se dejó el valor anterior (" + EdicionRapidaArticulo.Mostrar(campo, edicion.ValorOriginal) + ") y no se cambió nada en la base.\n\n" +
                       "Detalle: " + ex.Message, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor.Current = cursorAnterior;
                _procesandoEdicion = false;
                if (!dgvArticulos.IsDisposed)
                    dgvArticulos.InvalidateCell(edicion.Celda);
            }
        }

        // La grilla puede estar mostrando una lista distinta de la completa (búsqueda por marca / rubro, "solo modificados"):
        // el mismo artículo se actualiza también en la lista completa para que el filtro no muestre el valor viejo.
        private void AsignarEnGrillaYLista(Articulos articulo, CampoEdicionRapida campo, decimal valor)
        {
            EdicionRapidaArticulo.Asignar(articulo, campo, valor);
            foreach (Articulos otro in listaArticulos)
            {
                if (otro.Id == articulo.Id && !ReferenceEquals(otro, articulo))
                    EdicionRapidaArticulo.Asignar(otro, campo, valor);
            }
        }

        // Red de seguridad: si algo no se puede convertir, la grilla no muestra su cuadro de error ni lanza la excepción.
        private void DgvArticulos_DataError(object sender, DataGridViewDataErrorEventArgs e)
        {
            e.ThrowException = false;
            e.Cancel = false;

            // Solo se marca un error al confirmar un valor. Un error al DIBUJAR la celda no se marca: pintarla de rojo
            // la volvería a dibujar y dispararía otra vez este mismo evento, sin fin.
            bool alConfirmar = (e.Context & (DataGridViewDataErrorContexts.Commit | DataGridViewDataErrorContexts.Parsing)) != 0;
            if (alConfirmar && e.RowIndex >= 0 && e.ColumnIndex >= 0 && e.RowIndex < dgvArticulos.Rows.Count)
                MarcarError(dgvArticulos[e.ColumnIndex, e.RowIndex], "Valor no válido. Se dejó el valor anterior.");
        }

        private void MarcarError(DataGridViewCell celda, string mensaje)
        {
            if (celda == null || celda.DataGridView == null)
                return;
            celda.ErrorText = mensaje;   // ícono rojo en la celda, con el motivo al pasar el mouse
            Resaltar(celda, FondoError);
            MostrarAviso(mensaje, Tema.Peligro);   // el mismo motivo en la línea de avisos, sin tener que usar el mouse
        }

        // Pinta la celda un momento (verde = guardado, rojo = no se guardó) y la vuelve a su color.
        private void Resaltar(DataGridViewCell celda, Color fondo)
        {
            if (celda == null || celda.DataGridView == null)
                return;

            celda.Style.BackColor = fondo;
            celda.Style.SelectionBackColor = fondo;

            Timer temporizador = new Timer { Interval = 1800 };
            temporizador.Tick += (s, e) =>
            {
                temporizador.Stop();
                temporizador.Dispose();
                if (IsDisposed || celda.DataGridView == null || celda.Style.BackColor != fondo)
                    return;
                celda.Style.BackColor = Color.Empty;
                celda.Style.SelectionBackColor = Color.Empty;
            };
            temporizador.Start();
        }

        private void Avisar(string mensaje, MessageBoxIcon icono)
        {
            if (IsDisposed || !IsHandleCreated)
                return;
            BeginInvoke(new Action(() =>
            {
                if (!IsDisposed)
                    MessageBox.Show(this, mensaje, "Artículos", MessageBoxButtons.OK, icono);
            }));
        }
    }
}
