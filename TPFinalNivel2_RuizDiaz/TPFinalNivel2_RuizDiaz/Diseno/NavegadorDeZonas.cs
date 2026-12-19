using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace TPFinalNivel2_RuizDiaz.Diseno
{
    // Una zona de la pantalla a la que se salta con ← / →: su contenedor y, en orden, los controles que conviene
    // enfocar al entrar. Si ninguno se puede enfocar (deshabilitado, oculto), se usa el primero de la zona en el
    // orden de tabulación.
    public sealed class ZonaDeFoco
    {
        private readonly Func<IEnumerable<Control>> _preferidos;

        public ZonaDeFoco(string nombre, Control contenedor, Func<IEnumerable<Control>> preferidos = null)
        {
            if (contenedor == null) throw new ArgumentNullException(nameof(contenedor));
            Nombre = nombre;
            Contenedor = contenedor;
            _preferidos = preferidos ?? (() => Enumerable.Empty<Control>());
        }

        public string Nombre { get; private set; }
        public Control Contenedor { get; private set; }

        public IEnumerable<Control> Preferidos()
        {
            return _preferidos() ?? Enumerable.Empty<Control>();
        }
    }

    // Navegación horizontal entre zonas de una pantalla con Flecha Izquierda / Flecha Derecha (en ciclo).
    //
    // Resguardos, para no pisar la escritura ni los atajos:
    //   - Solo se atienden ← y → solas, o con Alt. Cualquier otra tecla (F1..F12, Ctrl+P, Enter, ↑/↓) sigue su camino.
    //   - En un cuadro de texto, ← / → mueven el cursor (no se cambia de zona).
    //   - En un ComboBox editable: con la lista abierta nunca se cambia de zona; cerrado, solo si no se está editando
    //     (texto vacío o todo seleccionado, que es como queda al entrar o después de confirmar / Esc). Si el usuario
    //     escribió algo, ← / → mueven el cursor dentro del texto.
    //   - Alt + ← / → cambia de zona siempre (salvo con la lista del combo abierta): sirve para salir del combo a mitad
    //     de una edición.
    public sealed class NavegadorDeZonas
    {
        private readonly List<ZonaDeFoco> _zonas;

        public NavegadorDeZonas(params ZonaDeFoco[] zonas)
        {
            if (zonas == null || zonas.Length == 0) throw new ArgumentException("Hace falta al menos una zona.", nameof(zonas));
            _zonas = zonas.ToList();
        }

        public IReadOnlyList<ZonaDeFoco> Zonas
        {
            get { return _zonas; }
        }

        // Para ProcessCmdKey: devuelve true si la tecla cambió el foco de zona (y entonces ya está atendida).
        public bool Procesar(Keys keyData, Control foco)
        {
            bool haciaDerecha;
            if (!EsTeclaDeZona(keyData, out haciaDerecha) || !PermiteCambiarDeZona(foco, keyData))
                return false;

            return Mover(foco, haciaDerecha);
        }

        // Enfoca la zona siguiente (o anterior) a la que contiene 'foco'. Las zonas sin nada enfocable se saltean.
        public bool Mover(Control foco, bool haciaDerecha)
        {
            int actual = IndiceDeZona(foco);
            for (int paso = 1; paso <= _zonas.Count; paso++)
            {
                int indice = SiguienteIndice(actual, paso, _zonas.Count, haciaDerecha);
                if (indice == actual)
                    break;   // se dio toda la vuelta sin encontrar otra zona enfocable

                Control destino = ResolverDestino(_zonas[indice]);
                if (destino != null && destino.Focus())
                    return true;
            }

            return false;
        }

        // Índice de la zona que contiene al control, o -1 si está fuera de todas.
        public int IndiceDeZona(Control control)
        {
            if (control == null)
                return -1;

            for (int i = 0; i < _zonas.Count; i++)
            {
                Control contenedor = _zonas[i].Contenedor;
                if (ReferenceEquals(contenedor, control) || contenedor.Contains(control))
                    return i;
            }

            return -1;
        }

        // Ciclo: desde fuera de toda zona (-1), → entra en la primera y ← en la última.
        public static int SiguienteIndice(int actual, int paso, int cantidad, bool haciaDerecha)
        {
            if (actual < 0)
                return haciaDerecha ? (paso - 1) % cantidad : (cantidad - paso % cantidad) % cantidad;

            int desplazamiento = haciaDerecha ? paso : -paso;
            return ((actual + desplazamiento) % cantidad + cantidad) % cantidad;
        }

        public static bool EsTeclaDeZona(Keys keyData, out bool haciaDerecha)
        {
            Keys tecla = keyData & Keys.KeyCode;
            Keys modificadores = keyData & Keys.Modifiers;
            haciaDerecha = tecla == Keys.Right;

            return (tecla == Keys.Left || tecla == Keys.Right) && (modificadores == Keys.None || modificadores == Keys.Alt);
        }

        // ¿Esta tecla puede usarse para cambiar de zona con el foco en este control, o es del control (escritura)?
        public static bool PermiteCambiarDeZona(Control foco, Keys keyData)
        {
            bool conAlt = (keyData & Keys.Modifiers) == Keys.Alt;

            var combo = foco as ComboBox;
            if (combo != null)
            {
                if (combo.DroppedDown)
                    return false;   // la lista abierta es del combo
                if (combo.DropDownStyle == ComboBoxStyle.DropDownList)
                    return true;    // no hay texto que editar
                return conAlt || ComboSinEdicion(combo);
            }

            if (foco is TextBoxBase || foco is UpDownBase)
                return conAlt;

            return true;
        }

        // El combo está "en reposo": vacío o con todo el texto seleccionado (lo que se escriba lo reemplaza entero).
        // Mientras se escribe (o con el autocompletado sugiriendo) la selección es parcial o es solo el cursor.
        public static bool ComboSinEdicion(ComboBox combo)
        {
            int largo = (combo.Text ?? string.Empty).Length;
            if (largo == 0)
                return true;

            return combo.SelectionStart == 0 && combo.SelectionLength == largo;
        }

        // El control que recibe el foco al entrar en la zona: el primer preferido que se pueda enfocar; si no,
        // el primero de la zona en orden de tabulación. Null si en la zona no hay nada enfocable.
        public static Control ResolverDestino(ZonaDeFoco zona)
        {
            if (zona == null)
                return null;

            Control preferido = zona.Preferidos().FirstOrDefault(c => c != null && SePuedeEnfocar(c) && zona.Contenedor.Contains(c));
            return preferido ?? PrimerEnfocable(zona.Contenedor);
        }

        public static Control PrimerEnfocable(Control contenedor)
        {
            return EnOrdenDeTabulacion(contenedor).FirstOrDefault(SePuedeEnfocar);
        }

        public static bool SePuedeEnfocar(Control control)
        {
            // CanSelect ya mira que el control y todos sus contenedores estén visibles y habilitados.
            return control != null && !control.IsDisposed && control.TabStop && control.CanSelect;
        }

        // Descendientes en el orden en que los recorre Tab: por TabIndex y, a igualdad, por el orden en Controls.
        private static IEnumerable<Control> EnOrdenDeTabulacion(Control contenedor)
        {
            foreach (Control hijo in contenedor.Controls.Cast<Control>().OrderBy(c => c.TabIndex))
            {
                yield return hijo;
                foreach (Control nieto in EnOrdenDeTabulacion(hijo))
                    yield return nieto;
            }
        }
    }
}
