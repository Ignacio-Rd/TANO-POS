using System;
using System.Collections.Generic;
using System.Linq;

namespace Negocio_
{
    // Los productos que el usuario saca a mano (con la X) de la lista "Productos a modificar" del cambio de precios.
    // Vive solo en memoria y vale para UN filtro: cuando cambia lo que elige la pantalla (rubro, marca, marca exceptuada,
    // códigos exceptuados o código de producto) se vacía, porque la lista que se ve ya es otra.
    // No borra nada de la base ni toca el "EXCEPTO CÓDIGOS" del usuario: solo se suma al WHERE de Aplicar (IdsExcluidos).
    public class ExclusionesManuales
    {
        private readonly HashSet<int> _ids = new HashSet<int>();
        private readonly Stack<FilaVistaPrevia> _quitados = new Stack<FilaVistaPrevia>();   // para Deshacer (Ctrl+Z)
        private string _claveFiltro = "";

        public int Cantidad { get { return _ids.Count; } }

        public bool PuedeDeshacer { get { return _quitados.Count > 0; } }

        public bool Contiene(int idArticulo)
        {
            return _ids.Contains(idArticulo);
        }

        // Saca un producto de la lista. Devuelve false si ya estaba afuera (o es null).
        public bool Quitar(FilaVistaPrevia fila)
        {
            if (fila == null || !_ids.Add(fila.Id)) return false;
            _quitados.Push(fila);
            return true;
        }

        // Devuelve a la lista el último producto quitado (null si no hay nada para deshacer).
        public FilaVistaPrevia Deshacer()
        {
            if (_quitados.Count == 0) return null;
            FilaVistaPrevia fila = _quitados.Pop();
            _ids.Remove(fila.Id);
            return fila;
        }

        public void Limpiar()
        {
            _ids.Clear();
            _quitados.Clear();
        }

        // Llamar cada vez que se arma el alcance (al actualizar la lista y antes de aplicar). Si el filtro cambió
        // desde la última vez, vacía las exclusiones y devuelve true si había alguna. Un alcance null (todavía no se
        // eligió rubro/marca o no hay código) también cuenta como otro filtro.
        public bool SincronizarFiltro(AlcanceAjuste alcance)
        {
            string clave = ClaveFiltro(alcance);
            if (clave == _claveFiltro) return false;

            _claveFiltro = clave;
            bool habia = _ids.Count > 0 || _quitados.Count > 0;
            Limpiar();
            return habia;
        }

        // Las filas que siguen en la lista, en el mismo orden.
        public List<FilaVistaPrevia> Visibles(IEnumerable<FilaVistaPrevia> filas)
        {
            if (filas == null) return new List<FilaVistaPrevia>();
            return filas.Where(f => f != null && !_ids.Contains(f.Id)).ToList();
        }

        // Pasa las exclusiones al alcance que recibe AjustePreciosNegocio.Aplicar (y su conteo previo).
        public void AplicarA(AlcanceAjuste alcance)
        {
            if (alcance == null) throw new ArgumentNullException(nameof(alcance));

            alcance.IdsExcluidos = new HashSet<int>(_ids);
            // Para el informe, en el orden en que se quitaron (el primero quitado, primero).
            alcance.ExcluidosDescripcion = _quitados.Reverse()
                .Select(f => string.IsNullOrWhiteSpace(f.Codigo) ? f.Nombre : f.Codigo)
                .ToList();
        }

        // Qué identifica a un filtro de la pantalla. Lo que no cambia la lista (espacios o comas de más en
        // "EXCEPTO CÓDIGOS", mayúsculas) no cuenta como cambio: SQL Server compara los códigos sin mayúsculas.
        public static string ClaveFiltro(AlcanceAjuste alcance)
        {
            if (alcance == null) return "";

            IEnumerable<string> codigos = (alcance.CodigosExcluidos ?? new List<string>())
                .Select(c => (c ?? "").Trim().ToUpperInvariant())
                .Where(c => c.Length > 0)
                .Distinct()
                .OrderBy(c => c, StringComparer.Ordinal);

            return string.Join("|",
                alcance.Tipo ?? "",
                alcance.IdSeleccion.ToString(System.Globalization.CultureInfo.InvariantCulture),
                (alcance.Codigo ?? "").Trim().ToUpperInvariant(),
                alcance.IdMarcaExcluida.ToString(System.Globalization.CultureInfo.InvariantCulture),
                string.Join(",", codigos));
        }
    }
}
