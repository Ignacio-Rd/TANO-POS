using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Dominio;

namespace TPFinalNivel2_RuizDiaz.Caja
{
    // Desplegable de cajeros de la pantalla principal: empleados activos por nombre, con autocompletado que sugiere
    // y completa mientras se escribe (SuggestAppend sobre los ítems de la lista).
    //
    // Una elección cuenta recién cuando se CONFIRMA: Enter, o elegir un nombre de la lista abierta (con el mouse o con
    // las flechas y Enter). Moverse con las flechas sin abrir la lista o escribir a medias no dispara nada; si el foco se
    // va sin confirmar, el desplegable vuelve a mostrar al cajero vigente.
    //
    // Sin bucles: cuando el código cambia la selección (MostrarVigente) se levanta _cambiandoPorCodigo, y la elección
    // solo se avisa desde Enter / DropDownClosed, que el código nunca dispara. Así "No" en el diálogo de cierre restaura
    // al cajero vigente sin volver a preguntar.
    public class SelectorCajero
    {
        private readonly ComboBox _combo;
        private Empleado _vigente;
        private object _seleccionAlAbrir;
        private bool _cambiandoPorCodigo;

        public SelectorCajero(ComboBox combo)
        {
            if (combo == null) throw new ArgumentNullException(nameof(combo));
            _combo = combo;

            _combo.DropDownStyle = ComboBoxStyle.DropDown;
            _combo.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            _combo.AutoCompleteSource = AutoCompleteSource.ListItems;
            _combo.MaxDropDownItems = 12;

            _combo.DropDown += (s, e) => _seleccionAlAbrir = _combo.SelectedItem;
            _combo.DropDownClosed += AlCerrarLista;
            _combo.KeyDown += AlPresionarTecla;
            _combo.Leave += (s, e) => MostrarVigente(_vigente);
            // Al entrar se selecciona todo: lo que se escribe reemplaza al nombre vigente (no se le agrega al final).
            _combo.Enter += (s, e) =>
            {
                if (_combo.IsHandleCreated)
                    _combo.BeginInvoke(new Action(_combo.SelectAll));
            };
        }

        // Se avisa una vez por cada elección confirmada por el usuario.
        public event Action<Empleado> Elegido;

        // Se confirmó con Enter un texto que no corresponde a ningún empleado (o a varios): el desplegable vuelve al vigente.
        public event Action<string> SinCoincidencia;

        public Empleado Vigente
        {
            get { return _vigente; }
        }

        public void Cargar(IEnumerable<Empleado> activos, Empleado vigente)
        {
            _cambiandoPorCodigo = true;
            try
            {
                _combo.BeginUpdate();
                _combo.Items.Clear();
                foreach (Empleado empleado in (activos ?? Enumerable.Empty<Empleado>()).OrderBy(e => e.Nombre, StringComparer.CurrentCultureIgnoreCase))
                    _combo.Items.Add(empleado);

                // El cajero vigente aparece aunque lo hayan desactivado después de abrir el turno.
                if (vigente != null && !_combo.Items.Cast<Empleado>().Any(e => e.Id == vigente.Id))
                    _combo.Items.Add(vigente);
                _combo.EndUpdate();
            }
            finally
            {
                _cambiandoPorCodigo = false;
            }

            MostrarVigente(vigente);
        }

        // Muestra al cajero vigente (o deja vacío si la caja está cerrada) sin avisar ninguna elección.
        public void MostrarVigente(Empleado vigente)
        {
            if (_cambiandoPorCodigo)
                return;

            _cambiandoPorCodigo = true;
            try
            {
                _vigente = vigente;
                Empleado item = vigente == null ? null : _combo.Items.Cast<Empleado>().FirstOrDefault(e => e.Id == vigente.Id);
                if (item != null)
                {
                    _combo.SelectedItem = item;
                }
                else
                {
                    _combo.SelectedIndex = -1;
                    _combo.Text = string.Empty;
                }

                if (_combo.Focused)
                    _combo.SelectAll();           // lo próximo que se escriba reemplaza al nombre, no se le pega al final
                else
                    _combo.SelectionLength = 0;   // sin el nombre resaltado cuando el foco está en otro lado
            }
            finally
            {
                _cambiandoPorCodigo = false;
            }
        }

        // Confirma lo que hay en el desplegable (el ítem elegido o el nombre escrito). Lo usan Enter y la lista al cerrarse.
        public void ConfirmarSeleccionActual()
        {
            if (_cambiandoPorCodigo)
                return;

            Empleado elegido = Resolver();
            if (elegido == null)
            {
                string texto = (_combo.Text ?? string.Empty).Trim();
                MostrarVigente(_vigente);

                Action<string> aviso = SinCoincidencia;
                if (texto.Length > 0 && aviso != null)
                    aviso(texto);
                return;
            }

            if (_vigente != null && elegido.Id == _vigente.Id)
                return;   // volvió a elegir al mismo: no hay cambio

            Action<Empleado> manejador = Elegido;
            if (manejador != null)
                manejador(elegido);
        }

        // El ítem elegido, o el empleado cuyo nombre coincide con lo escrito (completo, o el único que empieza así).
        internal Empleado Resolver()
        {
            return ResolverEmpleado(_combo);
        }

        internal static Empleado ResolverEmpleado(ComboBox combo)
        {
            var item = combo.SelectedItem as Empleado;
            string texto = (combo.Text ?? string.Empty).Trim();

            if (item != null && string.Equals(item.Nombre, texto, StringComparison.CurrentCultureIgnoreCase))
                return item;
            if (texto.Length == 0)
                return null;

            List<Empleado> empleados = combo.Items.Cast<Empleado>().ToList();
            Empleado exacto = empleados.FirstOrDefault(e => string.Equals(e.Nombre, texto, StringComparison.CurrentCultureIgnoreCase));
            if (exacto != null)
                return exacto;

            List<Empleado> empiezan = empleados.Where(e => e.Nombre.StartsWith(texto, StringComparison.CurrentCultureIgnoreCase)).ToList();
            return empiezan.Count == 1 ? empiezan[0] : null;
        }

        private void AlPresionarTecla(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && !_combo.DroppedDown)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;   // sin el "ding" de Windows
                ConfirmarSeleccionActual();
            }
            else if (e.KeyCode == Keys.Escape && !_combo.DroppedDown)
            {
                MostrarVigente(_vigente);
            }
            else if (e.KeyData == (Keys.Control | Keys.A))
            {
                // El ComboBox de Windows no trae Ctrl+A.
                e.Handled = true;
                e.SuppressKeyPress = true;
                _combo.SelectAll();
            }
        }

        private void AlCerrarLista(object sender, EventArgs e)
        {
            // Esc al tener la lista abierta deja la selección como estaba: no es una elección.
            if (_cambiandoPorCodigo || ReferenceEquals(_combo.SelectedItem, _seleccionAlAbrir))
                return;

            // Se espera a que el ComboBox termine de cerrar la lista antes de mostrar un diálogo.
            if (_combo.IsHandleCreated)
                _combo.BeginInvoke(new Action(ConfirmarSeleccionActual));
            else
                ConfirmarSeleccionActual();
        }
    }
}
