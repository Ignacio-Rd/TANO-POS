using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Dominio;
using TPFinalNivel2_RuizDiaz.Diseno;

namespace TPFinalNivel2_RuizDiaz.Caja
{
    // "+ Sumar al turno": elige otro cajero para que atienda en el turno abierto sin cerrar la caja.
    // Lista solo los empleados activos que todavía no están en el turno. Enter acepta, Esc cancela.
    internal class ElegirCajeroForm : Form
    {
        private readonly ComboBox _combo = new ComboBox();

        public ElegirCajeroForm(IEnumerable<Empleado> disponibles, string cajerosActuales)
        {
            Text = "Sumar cajero al turno";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(440, 190);
            BackColor = Tema.Fondo;
            Font = Tema.Fuente(10f);

            var explicacion = new Label
            {
                Text = "Atienden ahora: " + cajerosActuales + "." + Environment.NewLine +
                       "¿Quién se suma? (hasta " + TurnoCaja.MaximoCajeros + " cajeros por turno)",
                Location = new Point(20, 16),
                Size = new Size(400, 48)
            };

            _combo.DropDownStyle = ComboBoxStyle.DropDown;
            _combo.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            _combo.AutoCompleteSource = AutoCompleteSource.ListItems;
            _combo.Location = new Point(20, 72);
            _combo.Width = 400;
            foreach (Empleado empleado in (disponibles ?? Enumerable.Empty<Empleado>()).OrderBy(e => e.Nombre, StringComparer.CurrentCultureIgnoreCase))
                _combo.Items.Add(empleado);

            var aceptar = new Button { Text = "SUMAR (Enter)", Size = new Size(150, 36), Location = new Point(120, 128) };
            var cancelar = new Button { Text = "CANCELAR (Esc)", Size = new Size(150, 36), Location = new Point(270, 128), DialogResult = DialogResult.Cancel };
            aceptar.Click += (s, e) => Aceptar();

            Controls.Add(explicacion);
            Controls.Add(_combo);
            Controls.Add(aceptar);
            Controls.Add(cancelar);
            AcceptButton = aceptar;
            CancelButton = cancelar;

            Estilizador.Aplicar(this);
            Shown += (s, e) => _combo.Focus();
        }

        public Empleado Elegido { get; private set; }

        private void Aceptar()
        {
            Empleado elegido = SelectorCajero.ResolverEmpleado(_combo);
            if (elegido == null)
            {
                MessageBox.Show("Elegí un empleado de la lista.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                _combo.Focus();
                return;
            }

            Elegido = elegido;
            DialogResult = DialogResult.OK;
        }
    }
}
