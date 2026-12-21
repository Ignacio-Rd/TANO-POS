using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Dominio;
using Negocio_;
using TPFinalNivel2_RuizDiaz.Caja;
using TPFinalNivel2_RuizDiaz.Diseno;

namespace TPFinalNivel2_RuizDiaz
{
    // Tarjeta "Turno de caja" de la pantalla principal:
    //   - Desplegable de cajeros (activos, por nombre, con autocompletado). Confirmar un cajero con la caja cerrada abre
    //     el turno; con la caja abierta pregunta si se cierra la del cajero vigente (Sí: cierra, imprime y abre otro turno;
    //     No: vuelve a mostrar al vigente y no toca la base).
    //   - "+ Sumar al turno": otro cajero en el mismo turno, sin cerrar (hasta 3).
    //   - "Cerrar caja": registra la hora de cierre e imprime el informe de fondos de la franja del turno.
    // La lógica está en Caja/ControladorTurno.cs; acá solo hay controles y mensajes.
    public partial class FormularioPrincipal
    {
        private ControladorTurno _turno;
        private SelectorCajero _selector;
        private ComboBox _cmbCajero;
        private Label _lblEstadoTurno, _lblCajeros;
        private BotonPlano _btnSumarCajero, _btnCerrarCaja;
        private Label _lblCajeroEncabezado;
        private readonly ToolTip _ayudaTurno = new ToolTip();
        private bool _operandoTurno;   // mientras se cierra / imprime no se acepta otra operación

        private TarjetaPanel ConstruirTarjetaTurno()
        {
            _turno = new ControladorTurno(new TurnoCajaNegocio(), Confirmar);

            var tarjeta = new TarjetaPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 16, 16),
                Titulo = "Turno de caja"
            };

            var pila = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                BackColor = Color.Transparent
            };
            pila.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            pila.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

            _lblEstadoTurno = new Label
            {
                Text = "Consultando la caja...",
                Font = Tema.Fuente(10.5f, true),
                ForeColor = Tema.Texto,
                Dock = DockStyle.Fill,
                Height = 26,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 0, 0, 2)
            };

            var lblCajero = new Label
            {
                Text = "CAJERO/A  (escribí o elegí y Enter)",
                Font = Tema.Fuente(8.5f, true),
                ForeColor = Tema.TextoSuave,
                Dock = DockStyle.Fill,
                Height = 20,
                TextAlign = ContentAlignment.BottomLeft,
                BackColor = Color.Transparent,
                Margin = Padding.Empty
            };

            _cmbCajero = new ComboBox
            {
                Dock = DockStyle.Fill,
                Font = Tema.Fuente(11f),
                Margin = new Padding(0, 2, 0, 6)
            };
            _selector = new SelectorCajero(_cmbCajero);
            _selector.Elegido += AlElegirCajero;
            _selector.SinCoincidencia += texto =>
                MessageBox.Show(this, "No hay un empleado activo que se llame \"" + texto + "\"." + Environment.NewLine +
                                "Escribí el nombre completo o elegilo de la lista.", "Caja",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);

            _lblCajeros = new Label
            {
                Text = " ",
                Font = Tema.Fuente(9.5f),
                ForeColor = Tema.TextoSuave,
                Dock = DockStyle.Fill,
                Height = 24,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 0, 0, 6)
            };

            _btnSumarCajero = new BotonPlano
            {
                Text = "+ Sumar al turno",
                Variante = VarianteBoton.Secundario,
                Dock = DockStyle.Fill,
                Height = 44,
                Margin = new Padding(0, 0, 6, 8),
                Font = Tema.Fuente(10.5f, true),
                Enabled = false
            };
            _btnSumarCajero.Click += (s, e) => SumarCajero();

            _btnCerrarCaja = new BotonPlano
            {
                Text = "Cerrar caja",
                Variante = VarianteBoton.Peligro,
                Dock = DockStyle.Fill,
                Height = 44,
                Margin = new Padding(6, 0, 0, 8),
                Font = Tema.Fuente(10.5f, true),
                Enabled = false
            };
            _btnCerrarCaja.Click += (s, e) => { var tarea = CerrarCajaAsync(); };

            var lnkEmpleados = new LinkLabel
            {
                Text = "Empleados (Ctrl+E)",
                Font = Tema.Fuente(9f),
                AutoSize = true,
                LinkColor = Tema.Primario,
                ActiveLinkColor = Tema.PrimarioHover,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 2, 0, 0)
            };
            lnkEmpleados.LinkClicked += (s, e) => AbrirEmpleados();

            AgregarFila(pila, _lblEstadoTurno);
            AgregarFila(pila, lblCajero);
            AgregarFila(pila, _cmbCajero);
            AgregarFila(pila, _lblCajeros);
            int filaBotones = pila.RowStyles.Count;
            pila.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            pila.Controls.Add(_btnSumarCajero, 0, filaBotones);
            pila.Controls.Add(_btnCerrarCaja, 1, filaBotones);
            AgregarFila(pila, lnkEmpleados);

            _ayudaTurno.SetToolTip(_btnSumarCajero, "Otro cajero atiende en el mismo turno, sin cerrar la caja (hasta " + TurnoCaja.MaximoCajeros + ").");
            _ayudaTurno.SetToolTip(_btnCerrarCaja, "Registra la hora de cierre e imprime el informe de fondos del turno.");
            tarjeta.Disposed += (s, e) => _ayudaTurno.Dispose();

            _atajos[Keys.Control | Keys.E] = AbrirEmpleados;

            tarjeta.Controls.Add(pila);
            return tarjeta;
        }

        private static void AgregarFila(TableLayoutPanel pila, Control control)
        {
            int fila = pila.RowStyles.Count;
            pila.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            pila.Controls.Add(control, 0, fila);
            pila.SetColumnSpan(control, 2);
        }

        private bool Confirmar(string pregunta)
        {
            return MessageBox.Show(this, pregunta, "Caja", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                                   MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        // ---------- Carga ----------

        // Lee el turno abierto y los empleados activos y actualiza la tarjeta y el chip del encabezado.
        private async Task CargarTurnoAsync()
        {
            if (_turno == null || IsDisposed)
                return;

            try
            {
                List<Empleado> activos = null;
                await Task.Run(() =>
                {
                    _turno.Refrescar();
                    activos = new EmpleadoNegocio().Listar(true);
                });

                if (IsDisposed)
                    return;

                _selector.Cargar(activos, _turno.CajeroVigente);
                MostrarTurno();

                if (activos.Count == 0 && _turno.TurnoAbierto == null)
                    _lblCajeros.Text = "Todavía no hay empleados: cargalos en Empleados (Ctrl+E).";
            }
            catch (Exception ex)
            {
                if (IsDisposed)
                    return;

                RegistroErrores.Registrar(ex, "Pantalla principal: consultar el turno de caja");
                _lblEstadoTurno.Text = "No se pudo consultar la caja";
                _lblEstadoTurno.ForeColor = Tema.Peligro;
                _lblCajeros.Text = ex.Message;
                _btnSumarCajero.Enabled = false;
                _btnCerrarCaja.Enabled = false;
            }
        }

        private void MostrarTurno()
        {
            TurnoCaja turno = _turno.TurnoAbierto;
            bool abierta = turno != null;

            if (abierta)
            {
                _lblEstadoTurno.Text = "Caja abierta  ·  Turno N° " + turno.Id + "  ·  desde " +
                                       turno.FechaHoraInicio.ToString(turno.FechaHoraInicio.Date == DateTime.Today ? "HH:mm" : "dd/MM HH:mm");
                _lblEstadoTurno.ForeColor = Tema.Exito;
                _lblCajeros.Text = "Atiende" + (turno.Cajeros.Count > 1 ? "n" : "") + ": " + turno.NombresCajeros +
                                   "  (" + turno.Cajeros.Count + " de " + TurnoCaja.MaximoCajeros + ")";
            }
            else
            {
                _lblEstadoTurno.Text = "Caja cerrada";
                _lblEstadoTurno.ForeColor = Tema.Aviso;
                _lblCajeros.Text = "Elegí el cajero y Enter para abrir la caja.";
            }

            _btnSumarCajero.Enabled = abierta && !_operandoTurno && turno.Cajeros.Count < TurnoCaja.MaximoCajeros;
            _btnCerrarCaja.Enabled = abierta && !_operandoTurno;
            _cmbCajero.Enabled = !_operandoTurno;

            string encabezado = abierta ? turno.NombresCajeros : "Caja cerrada";
            if (_lblCajeroEncabezado != null)
            {
                _lblCajeroEncabezado.Text = encabezado;
                _ayudaTurno.SetToolTip(_lblCajeroEncabezado, encabezado);
            }
        }

        // ---------- Acciones ----------

        private void AlElegirCajero(Empleado empleado)
        {
            if (_operandoTurno)
            {
                _selector.MostrarVigente(_turno.CajeroVigente);
                return;
            }

            ResultadoTurno resultado = Ejecutar(() => _turno.ElegirCajero(empleado));
            var tarea = TerminarOperacionAsync(resultado);
        }

        private void SumarCajero()
        {
            if (_operandoTurno || _turno.TurnoAbierto == null)
                return;

            List<Empleado> disponibles;
            try
            {
                disponibles = new EmpleadoNegocio().Listar(true)
                    .Where(e => _turno.TurnoAbierto.Cajeros.All(c => c.Id != e.Id))
                    .ToList();
            }
            catch (Exception ex)
            {
                AvisarError(ex, "No se pudo leer la lista de empleados");
                return;
            }

            if (disponibles.Count == 0)
            {
                MessageBox.Show(this, "No quedan empleados activos para sumar al turno.", "Caja",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (var dialogo = new ElegirCajeroForm(disponibles, _turno.TurnoAbierto.NombresCajeros))
            {
                if (dialogo.ShowDialog(this) != DialogResult.OK)
                    return;

                ResultadoTurno resultado = Ejecutar(() => _turno.SumarCajero(dialogo.Elegido));
                var tarea = TerminarOperacionAsync(resultado);
            }
        }

        private async Task CerrarCajaAsync()
        {
            if (_operandoTurno)
                return;

            ResultadoTurno resultado = Ejecutar(() => _turno.CerrarCaja());
            await TerminarOperacionAsync(resultado);
        }

        // Corre la operación del controlador; si la base la rechaza (por ejemplo, otra caja ya abrió un turno) lo informa
        // como "Rechazado" para que la pantalla vuelva al estado real.
        private ResultadoTurno Ejecutar(Func<ResultadoTurno> operacion)
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                return operacion();
            }
            catch (InvalidOperationException ex)
            {
                return new ResultadoTurno { Estado = EstadoOperacionTurno.Rechazado, Mensaje = ex.Message };
            }
            catch (Exception ex)
            {
                RegistroErrores.Registrar(ex, "Pantalla principal: turno de caja");
                return new ResultadoTurno { Estado = EstadoOperacionTurno.Rechazado, Mensaje = "No se pudo guardar en la base: " + ex.Message };
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private async Task TerminarOperacionAsync(ResultadoTurno resultado)
        {
            if (resultado.Estado == EstadoOperacionTurno.Rechazado)
            {
                MessageBox.Show(this, resultado.Mensaje, "Caja", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                await CargarTurnoAsync();   // vuelve a lo que dice la base
                return;
            }

            if (resultado.HayQueRestaurarSeleccion || resultado.Estado == EstadoOperacionTurno.SinCambios)
            {
                _selector.MostrarVigente(_turno.CajeroVigente);
                return;
            }

            _selector.MostrarVigente(_turno.CajeroVigente);
            MostrarTurno();

            if (resultado.TurnoCerrado != null)
            {
                _operandoTurno = true;
                MostrarTurno();
                try
                {
                    await ImpresionCierreCaja.ImprimirAsync(this, resultado.TurnoCerrado);
                }
                finally
                {
                    _operandoTurno = false;
                    if (!IsDisposed)
                        MostrarTurno();
                }

                var tarea = ActualizarIndicadoresAsync();
            }
        }

        private void AbrirEmpleados()
        {
            AbrirModulo(() => new EmpleadosForm());
            var tarea = CargarTurnoAsync();
        }

        private void AvisarError(Exception ex, string titulo)
        {
            RegistroErrores.Registrar(ex, "Pantalla principal: " + titulo);
            MessageBox.Show(this, titulo + ": " + ex.Message, "Caja", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
