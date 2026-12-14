using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Negocio_;
using TPFinalNivel2_RuizDiaz.Diseno;

namespace TPFinalNivel2_RuizDiaz.Auditoria
{
    // Informe del último cambio masivo de precios (antes/después por artículo) con opción de deshacerlo.
    internal class InformeCambioPreciosForm : Form
    {
        private readonly AjustePreciosNegocio _negocio = new AjustePreciosNegocio();
        private readonly ResumenAjuste _ajuste;
        private readonly DataGridView _grilla = new DataGridView();
        private readonly Button _btnDeshacer = new Button();

        public bool SeDeshizo { get; private set; }

        public InformeCambioPreciosForm(ResumenAjuste ajuste)
        {
            _ajuste = ajuste;
            Text = "Informe del último cambio de precios";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(960, 540);
            MinimumSize = new Size(760, 380);
            BackColor = Tema.Fondo;
            Font = Tema.Fuente(10f);
            KeyPreview = true;

            string tipo = DescribirTipo(ajuste.TipoAjuste, ajuste.Valor);
            string resumen = $"Cambio Nº {ajuste.Id} — {ajuste.Fecha:dd/MM/yyyy HH:mm} — {ajuste.Usuario}\r\n" +
                             $"Alcance: {ajuste.Alcance}    Ajuste: {tipo}    Artículos modificados: {ajuste.CantidadArticulos}";
            if (!string.IsNullOrEmpty(ajuste.Excepciones))
                resumen += "\r\nExcepciones: " + ajuste.Excepciones;
            if (ajuste.Revertido)
                resumen += "\r\nESTE CAMBIO YA FUE DESHECHO el " + ajuste.FechaRevertido?.ToString("dd/MM/yyyy HH:mm");

            var cabecera = new Label
            {
                Text = resumen,
                ForeColor = ajuste.Revertido ? Tema.Aviso : Tema.Texto,
                AutoSize = false,
                Dock = DockStyle.Top,
                Height = string.IsNullOrEmpty(ajuste.Excepciones) && !ajuste.Revertido ? 62 : 82,
                Padding = new Padding(16, 10, 16, 0)
            };

            _grilla.Dock = DockStyle.Fill;
            _grilla.ReadOnly = true;
            _grilla.AllowUserToAddRows = false;
            _grilla.AllowUserToDeleteRows = false;
            _grilla.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grilla.RowHeadersVisible = false;
            Tema.EstilizarGrilla(_grilla, 30, true);

            _btnDeshacer.Text = "DESHACER ESTE CAMBIO";
            _btnDeshacer.Size = new Size(220, 36);
            _btnDeshacer.Enabled = !ajuste.Revertido;
            _btnDeshacer.Click += (s, e) => Deshacer();

            var btnCerrar = new Button { Text = "CERRAR", Size = new Size(120, 36) };
            btnCerrar.Click += (s, e) => Close();

            var pie = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 52,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(12, 8, 12, 0)
            };
            pie.Controls.Add(btnCerrar);
            pie.Controls.Add(_btnDeshacer);

            Controls.Add(_grilla);
            Controls.Add(cabecera);
            Controls.Add(pie);
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
            Load += (s, e) => Cargar();
            Diseno.Estilizador.Aplicar(this);
        }

        internal static string DescribirTipo(string tipo, decimal valor)
        {
            string v = valor.ToString("0.##");
            switch (tipo)
            {
                case "PORC_COSTOVENTA": return v + "% a costo y venta";
                case "CIFRA_COSTOVENTA": return "$" + v + " a costo y venta";
                case "PORC_VENTA": return v + "% solo a venta";
                case "CIFRA_VENTA": return "$" + v + " solo a venta";
                case "PORC_COSTO": return v + "% solo a costo";
                case "CIFRA_COSTO": return "$" + v + " solo a costo";
                case "MODIFICACION": return "modificado a mano (precio y/o costo)";
                default: return tipo + " " + v;
            }
        }

        private void Cargar()
        {
            try
            {
                _grilla.DataSource = _negocio.Detalle(_ajuste.Id);
                Titulo("Codigo", "Código", null, 120);
                Titulo("Nombre", "Producto", null, 260);
                Titulo("CostoAntes", "Costo antes", "C2", 110);
                Titulo("CostoDespues", "Costo después", "C2", 110);
                Titulo("PrecioAntes", "Venta antes", "C2", 110);
                Titulo("PrecioDespues", "Venta después", "C2", 110);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Informe", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Close();
            }
        }

        private void Titulo(string columna, string texto, string formato, int ancho)
        {
            DataGridViewColumn c = _grilla.Columns[columna];
            if (c == null) return;
            c.HeaderText = texto;
            c.Width = ancho;
            if (formato != null) c.DefaultCellStyle.Format = formato;
        }

        private void Deshacer()
        {
            if (MessageBox.Show("Se van a devolver los precios de " + _ajuste.CantidadArticulos +
                    " artículos a como estaban antes de este cambio.\r\n\r\nLos artículos cuyo precio se modificó después no se tocan.\r\n\r\n¿Deshacer?",
                    "Deshacer cambio de precios", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                ResultadoRollback r = _negocio.DeshacerUltimo();
                SeDeshizo = true;
                string msg = r.Revertidos == 1
                    ? "1 artículo volvió a su precio anterior."
                    : r.Revertidos + " artículos volvieron a su precio anterior.";
                if (r.Omitidos > 0)
                    msg += "\r\n" + r.Omitidos + " no se tocaron porque su precio cambió después del ajuste.";
                MessageBox.Show(msg, "Cambio deshecho", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "No se pudo deshacer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
