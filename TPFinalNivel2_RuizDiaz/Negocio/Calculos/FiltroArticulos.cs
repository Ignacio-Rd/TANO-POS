using System;
using System.Collections.Generic;
using System.Linq;
using Dominio;

namespace Negocio_.Calculos
{
    // Filtros de la pantalla "Artículos" sobre la lista ya cargada (no consulta la base).
    // Se pueden usar los dos juntos: quedan los artículos que cumplen ambos.
    public static class FiltroArticulos
    {
        // El filtro por nombre arranca recién con 3 letras (como siempre), para no redibujar la grilla con cada tecla.
        public const int MinimoLetrasNombre = 3;

        // codigo: parte del código (desde el primer carácter; un código escaneado entero también sirve).
        // nombre: parte del nombre o de la marca.
        // Sin distinguir mayúsculas. Un filtro vacío (o un nombre de menos de 3 letras) no filtra.
        public static List<Articulos> Filtrar(IEnumerable<Articulos> articulos, string codigo, string nombre)
        {
            if (articulos == null)
                return new List<Articulos>();

            string c = (codigo ?? "").Trim();
            string n = (nombre ?? "").Trim();
            bool porCodigo = c.Length > 0;
            bool porNombre = n.Length >= MinimoLetrasNombre;

            return articulos
                .Where(a => a != null)
                .Where(a => !porCodigo || Contiene(a.codigo, c))
                .Where(a => !porNombre || Contiene(a.Nombre, n) || Contiene(a.Marca != null ? a.Marca.Descripcion : null, n))
                .ToList();
        }

        public static bool HayFiltro(string codigo, string nombre)
        {
            return (codigo ?? "").Trim().Length > 0 || (nombre ?? "").Trim().Length >= MinimoLetrasNombre;
        }

        private static bool Contiene(string texto, string buscado)
        {
            return texto != null && texto.IndexOf(buscado, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }
    }
}
