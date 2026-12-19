using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Dominio;
using Negocio_;
using TPFinalNivel2_RuizDiaz.Diseno;

namespace TPFinalNivel2_RuizDiaz.Caja
{
    // ABM de empleados (cajeros): alta, edición del nombre y activar / desactivar (baja lógica). Ordenado por nombre.
    //   Enter en el nombre = agregar (o guardar, si se está editando)
    //   F2 = editar el seleccionado    Supr = activar / desactivar    Esc = cancelar la edición, o cerrar
    internal class EmpleadosForm : Form
    {
        private readonly EmpleadoNegocio _negocio = new EmpleadoNegocio();

        private readonly TextBox _txtNombre = new TextBox();
        private readonly Button _btnGuardar = new Button();
        private readonly Button _btnCancelarEdicion = new Button();
        private readonly CheckBox _chkInactivos = new CheckBox();
        private readonly DataGridView _grilla = new DataGridView();
        private readonly Button _btnEditar = new Button();
        private readonly Button _btnEstado = new Button();
        private readonly Label _lblAviso = new Label();

        private Empleado _editando;   // null = el cuadro de texto agrega uno nuevo

        public EmpleadosForm()
        {
            Text = "Empleados";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(760, 520);
            MinimumSize = new Size(640, 420);
            BackColor = Tema.Fondo;
            Font = Tema.Fuente(10f);
            KeyPreview = true;

            var titulo = new Label
            {
                Text = "Empleados (cajeros)",
                Font = Tema.Fuente(15f, true),
                ForeColor = Tema.Texto,
                Dock = DockStyle.Top,
                Height = 44,
                Padding = new Padding(16, 10, 0, 0)
            };

            Controls.Add(ConstruirGrilla());
            Controls.Add(ConstruirEdicion());
            Controls.Add(titulo);
            Controls.Add(ConstruirPie());

            Load += (s, e) => Cargar(null);
            Shown += (s, e) => _txtNombre.Focus();

            Estilizador.Aplicar(this);
            // Esc lo maneja ProcessCmdKey (primero cancela la edición): sin el botón invisible del Estilizador.
            CancelButton = null;
        }

        // ---------- Armado ----------

        private Control ConstruirEdicion()
        {
            var barra = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 50,
                Padding = new Padding(12, 6, 12, 0),
                WrapContents = false
            };

            var etiqueta = new Label
            {
                Text = "Nombre:",
                AutoSize = true,
                Font = Tema.Fuente(10f, true),
                ForeColor = Tema.Texto,
                Margin = new Padding(4, 9, 6, 0)
            };

            _txtNombre.Width = 280;
            _txtNombre.MaxLength = Negocio_.Calculos.ReglasTurno.LargoMaximoNombre;
            _txtNombre.Margin = new Padding(0, 5, 12, 0);

            _btnGuardar.Text = "AGREGAR (Enter)";
            _btnGuardar.Size = new Size(160, 34);
            _btnGuardar.Margin = new Padding(0, 1, 8, 0);
            _btnGuardar.Click += (s, e) => Guardar();

            _btnCancelarEdicion.Text = "CANCELAR (Esc)";
            _btnCancelarEdicion.Size = new Size(150, 34);
            _btnCancelarEdicion.Margin = new Padding(0, 1, 0, 0);
            _btnCancelarEdicion.Visible = false;
            _btnCancelarEdicion.Click += (s, e) => TerminarEdicion();

            barra.Controls.Add(etiqueta);
            barra.Controls.Add(_txtNombre);
            barra.Controls.Add(_btnGuardar);
            barra.Controls.Add(_btnCancelarEdicion);

            AcceptButton = _btnGuardar;
            return barra;
        }

        private Control ConstruirGrilla()
        {
            _grilla.Dock = DockStyle.Fill;
            _grilla.ReadOnly = true;
            _grilla.AllowUserToAddRows = false;
            _grilla.AllowUserToDeleteRows = false;
            _grilla.AllowUserToResizeRows = false;
            _grilla.AutoGenerateColumns = false;
            _grilla.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grilla.MultiSelect = false;
            _grilla.RowHeadersVisible = false;
            _grilla.StandardTab = true;

            _grilla.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Nombre",
                HeaderText = "Nombre",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            _grilla.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Estado",
                HeaderText = "Estado",
                Width = 140,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });

            Tema.EstilizarGrilla(_grilla, 34, true);
            _grilla.SelectionChanged += (s, e) => ActualizarBotones();
            _grilla.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) EmpezarEdicion(); };

            var contenedor = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 4, 12, 0) };
            contenedor.Controls.Add(_grilla);
            return contenedor;
        }

        private Control ConstruirPie()
        {
            _chkInactivos.Text = "Mostrar también los inactivos";
            _chkInactivos.AutoSize = true;
            _chkInactivos.Dock = DockStyle.Left;
            _chkInactivos.CheckedChanged += (s, e) => Cargar(Seleccionado());

            _btnEditar.Text = "EDITAR (F2)";
            _btnEditar.Size = new Size(130, 36);
            _btnEditar.Click += (s, e) => EmpezarEdicion();

            _btnEstado.Text = "DESACTIVAR (Supr)";
            _btnEstado.Size = new Size(190, 36);
            _btnEstado.Click += (s, e) => CambiarEstado();

            var btnCerrar = new Button { Text = "CERRAR (Esc)", Size = new Size(140, 36) };
            btnCerrar.Click += (s, e) => Close();

            var botones = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false
            };
            botones.Controls.Add(btnCerrar);
            botones.Controls.Add(_btnEstado);
            botones.Controls.Add(_btnEditar);

            _lblAviso.Dock = DockStyle.Bottom;
            _lblAviso.Height = 22;
            _lblAviso.ForeColor = Tema.TextoSuave;
            _lblAviso.Text = "Los empleados no se borran: se desactivan y dejan de aparecer en la caja.";

            var fila = new Panel { Dock = DockStyle.Top, Height = 44 };
            fila.Controls.Add(_chkInactivos);
            fila.Controls.Add(botones);

            var pie = new Panel { Dock = DockStyle.Bottom, Height = 76, Padding = new Padding(12, 8, 12, 4) };
            pie.Controls.Add(fila);
            pie.Controls.Add(_lblAviso);
            return pie;
        }

        // ---------- Teclado ----------

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Escape:
                    if (_editando != null) TerminarEdicion();
                    else Close();
                    return true;

                case Keys.F2:
                    EmpezarEdicion();
                    return true;

                case Keys.Delete:
                    // En el cuadro de texto, Supr borra letras.
                    if (_txtNombre.Focused)
                        break;
                    CambiarEstado();
                    return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ---------- Acciones ----------

        private void Cargar(Empleado seleccionar)
        {
            try
            {
                List<Empleado> empleados = _negocio.Listar(!_chkInactivos.Checked);

                _grilla.Rows.Clear();
                foreach (Empleado empleado in empleados)
                {
                    int i = _grilla.Rows.Add(empleado.Nombre, empleado.Activo ? "Activo" : "Inactivo");
                    DataGridViewRow fila = _grilla.Rows[i];
                    fila.Tag = empleado;
                    if (!empleado.Activo)
                        fila.DefaultCellStyle.ForeColor = Tema.TextoSuave;
                }

                DataGridViewRow elegida = _grilla.Rows.Cast<DataGridViewRow>()
                    .FirstOrDefault(r => seleccionar != null && ((Empleado)r.Tag).Id == seleccionar.Id);
                if (elegida != null)
                {
                    elegida.Selected = true;
                    _grilla.CurrentCell = elegida.Cells[0];
                }

                ActualizarBotones();
            }
            catch (Exception ex)
            {
                Avisar(ex, "No se pudo cargar la lista de empleados");
            }
        }

        private Empleado Seleccionado()
        {
            return _grilla.CurrentRow == null ? null : _grilla.CurrentRow.Tag as Empleado;
        }

        private void ActualizarBotones()
        {
            Empleado empleado = Seleccionado();
            _btnEditar.Enabled = empleado != null;
            _btnEstado.Enabled = empleado != null;
            _btnEstado.Text = empleado != null && !empleado.Activo ? "ACTIVAR (Supr)" : "DESACTIVAR (Supr)";
        }

        private void Guardar()
        {
            string nombre = _txtNombre.Text;
            try
            {
                Empleado guardado;
                if (_editando == null)
                {
                    int id = _negocio.Agregar(nombre);
                    guardado = new Empleado { Id = id };
                }
                else
                {
                    _negocio.Modificar(_editando.Id, nombre);
                    guardado = _editando;
                }

                TerminarEdicion();
                Cargar(guardado);
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(ex.Message, "Empleados", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtNombre.Focus();
                _txtNombre.SelectAll();
            }
            catch (Exception ex)
            {
                Avisar(ex, "No se pudo guardar el empleado");
            }
        }

        private void EmpezarEdicion()
        {
            Empleado empleado = Seleccionado();
            if (empleado == null)
                return;

            _editando = empleado;
            _txtNombre.Text = empleado.Nombre;
            _btnGuardar.Text = "GUARDAR (Enter)";
            _btnCancelarEdicion.Visible = true;
            _txtNombre.Focus();
            _txtNombre.SelectAll();
        }

        private void TerminarEdicion()
        {
            _editando = null;
            _txtNombre.Clear();
            _btnGuardar.Text = "AGREGAR (Enter)";
            _btnCancelarEdicion.Visible = false;
            _txtNombre.Focus();
        }

        private void CambiarEstado()
        {
            Empleado empleado = Seleccionado();
            if (empleado == null)
                return;

            bool activar = !empleado.Activo;
            string pregunta = activar
                ? "¿Volver a activar a " + empleado.Nombre + "?"
                : "¿Desactivar a " + empleado.Nombre + "?\n\nDeja de aparecer en la lista de cajeros (no se borra).";
            if (MessageBox.Show(pregunta, "Empleados", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                                MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            try
            {
                _negocio.CambiarEstado(empleado.Id, activar);
                Cargar(empleado);
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(ex.Message, "Empleados", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                Avisar(ex, "No se pudo cambiar el estado del empleado");
            }
        }

        private void Avisar(Exception ex, string titulo)
        {
            RegistroErrores.Registrar(ex, "Empleados: " + titulo);
            MessageBox.Show(titulo + ": " + ex.Message, "Empleados", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
