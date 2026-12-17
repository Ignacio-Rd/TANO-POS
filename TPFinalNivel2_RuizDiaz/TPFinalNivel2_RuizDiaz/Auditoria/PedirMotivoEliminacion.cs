using System;
using System.Drawing;
using System.Windows.Forms;
using TPFinalNivel2_RuizDiaz.Diseno;

namespace TPFinalNivel2_RuizDiaz.Auditoria
{
    // Pide quién elimina la venta y por qué (los dos obligatorios) antes de eliminarla.
    // Se maneja solo con teclado: escribir el nombre, Enter, escribir el motivo, Enter = eliminar, Esc = cancelar.
    internal class PedirMotivoEliminacion : Form
    {
        private const int LargoMinimo = 3;

        private readonly TextBox _nombre = new TextBox();
        private readonly TextBox _motivo = new TextBox();
        private readonly Label _error = new Label();

        public string Responsable
        {
            get { return _nombre.Text.Trim(); }
        }

        public string Motivo
        {
            get { return _motivo.Text.Trim(); }
        }

        // avisoExtra: un segundo cartel opcional, por ejemplo lo que el cliente entregó al fiar y también se anula.
        public PedirMotivoEliminacion(string resumenDeLaVenta, string avisoExtra = null)
        {
            Text = "Eliminar venta";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(520, 358);
            BackColor = Tema.Fondo;
            Font = Tema.Fuente(10f);
            KeyPreview = true;

            var titulo = new Label
            {
                Text = "Eliminar venta",
                Font = Tema.Fuente(15f, true),
                ForeColor = Tema.Texto,
                AutoSize = false,
                Location = new Point(24, 18),
                Size = new Size(472, 30)
            };

            var resumen = new Label
            {
                Text = resumenDeLaVenta,
                ForeColor = Tema.TextoSuave,
                AutoSize = false,
                Location = new Point(24, 52),
                Size = new Size(472, 22)
            };

            var aviso = new Label
            {
                Text = "Se van a devolver los productos al stock y va a quedar registrado quién la eliminó (con el nombre que escribas acá), cuándo y por qué.",
                ForeColor = Tema.Aviso,
                BackColor = Tema.AvisoFondo,
                AutoSize = false,
                Location = new Point(24, 82),
                Size = new Size(472, 54),
                Padding = new Padding(8, 6, 8, 6)
            };

            var etiquetaNombre = new Label
            {
                Text = "Tu nombre: quién elimina la venta (obligatorio)",
                Font = Tema.Fuente(9.5f, true),
                ForeColor = Tema.Texto,
                AutoSize = false,
                Location = new Point(24, 148),
                Size = new Size(472, 20)
            };

            _nombre.Location = new Point(24, 172);
            _nombre.Size = new Size(472, 28);
            _nombre.MaxLength = 100;
            _nombre.Font = Tema.Fuente(11f);

            var etiqueta = new Label
            {
                Text = "Motivo (obligatorio)",
                Font = Tema.Fuente(9.5f, true),
                ForeColor = Tema.Texto,
                AutoSize = false,
                Location = new Point(24, 212),
                Size = new Size(472, 20)
            };

            _motivo.Location = new Point(24, 236);
            _motivo.Size = new Size(472, 28);
            _motivo.MaxLength = 300;
            _motivo.Font = Tema.Fuente(11f);

            _error.ForeColor = Tema.Peligro;
            _error.AutoSize = false;
            _error.Location = new Point(24, 268);
            _error.Size = new Size(472, 20);

            var eliminar = new BotonPlano
            {
                Text = "Eliminar venta",
                Variante = VarianteBoton.Peligro,
                Atajo = "Enter",
                Location = new Point(246, 298),
                Size = new Size(250, 40)
            };
            eliminar.Click += (s, e) => Confirmar();

            var cancelar = new BotonPlano
            {
                Text = "Cancelar",
                Variante = VarianteBoton.Secundario,
                Atajo = "Esc",
                Location = new Point(24, 298),
                Size = new Size(200, 40)
            };
            cancelar.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            Controls.AddRange(new Control[] { titulo, resumen, aviso, etiquetaNombre, _nombre, etiqueta, _motivo, _error, eliminar, cancelar });
            CancelButton = cancelar;

            // El aviso puede ocupar más renglones que los previstos (la app no se escala con los DPI): toma el alto de su texto
            // y lo de abajo baja lo que haga falta.
            int altoAviso = TextRenderer.MeasureText(aviso.Text, Font, new Size(472 - 16, int.MaxValue), TextFormatFlags.WordBreak).Height + 14;
            if (altoAviso > aviso.Height)
            {
                int extraAviso = altoAviso - aviso.Height;
                foreach (Control c in Controls)
                    if (c.Top > aviso.Top)
                        c.Top += extraAviso;
                aviso.Height = altoAviso;
                ClientSize = new Size(ClientSize.Width, ClientSize.Height + extraAviso);
            }

            if (!string.IsNullOrWhiteSpace(avisoExtra))
            {
                var extra = new Label
                {
                    Text = avisoExtra,
                    Font = Tema.Fuente(10f, true),
                    ForeColor = Tema.Peligro,
                    BackColor = Tema.AvisoFondo,
                    AutoSize = false,
                    Location = new Point(24, aviso.Bottom + 8),
                    Padding = new Padding(8, 6, 8, 6)
                };
                // Alto según el texto (la app no se escala con los DPI: se mide con la misma fuente que se dibuja).
                Size medido = TextRenderer.MeasureText(avisoExtra, extra.Font, new Size(472 - 16, int.MaxValue), TextFormatFlags.WordBreak);
                extra.Size = new Size(472, medido.Height + 14);

                // Todo lo que está debajo del primer aviso baja para dejarle lugar.
                int corrimiento = extra.Height + 8;
                foreach (Control c in Controls)
                    if (c.Top > aviso.Top)
                        c.Top += corrimiento;
                ClientSize = new Size(ClientSize.Width, ClientSize.Height + corrimiento);
                Controls.Add(extra);
            }

            _motivo.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    Confirmar();
                }
            };

            // Enter en el nombre pasa al motivo (o avisa si falta); Enter en el motivo confirma.
            _nombre.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    if (NombreEsValido(_nombre.Text)) _motivo.Focus();
                    else Confirmar();
                }
            };

            // El cartel rojo se va apenas se corrige lo que faltaba.
            _nombre.TextChanged += (s, e) => _error.Text = string.Empty;
            _motivo.TextChanged += (s, e) => _error.Text = string.Empty;

            Shown += (s, e) => _nombre.Focus();
        }

        private static bool NombreEsValido(string nombre)
        {
            return Negocio_.VentaNegocio.NombreResponsableEsValido(nombre);
        }

        private void Confirmar()
        {
            if (!NombreEsValido(_nombre.Text))
            {
                _error.Text = "Escribí tu nombre: tiene que quedar registrado quién elimina la venta.";
                _nombre.Focus();
                return;
            }

            if (Motivo.Length < LargoMinimo)
            {
                _error.Text = "Escribí el motivo (por ejemplo: \"error de carga\", \"cliente devolvió\").";
                _motivo.Focus();
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
