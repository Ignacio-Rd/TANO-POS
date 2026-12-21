using System;
using System.Collections.Generic;
using System.Linq;

namespace Dominio
{
    // Turno de caja: empieza al confirmar el primer cajero y termina con "Cerrar caja".
    // Pueden atender hasta 3 cajeros en el mismo turno.
    public class TurnoCaja
    {
        public const int MaximoCajeros = 3;

        public int Id { get; set; }
        public DateTime FechaHoraInicio { get; set; }
        public DateTime? FechaHoraCierre { get; set; }
        public List<Empleado> Cajeros { get; set; } = new List<Empleado>();

        public bool Abierto
        {
            get { return !FechaHoraCierre.HasValue; }
        }

        // "Ana, Luis y Marta" (para el informe y los avisos).
        public string NombresCajeros
        {
            get { return UnirNombres(Cajeros.Select(c => c.Nombre)); }
        }

        public static string UnirNombres(IEnumerable<string> nombres)
        {
            List<string> lista = (nombres ?? Enumerable.Empty<string>())
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .ToList();

            if (lista.Count == 0)
                return string.Empty;
            if (lista.Count == 1)
                return lista[0];

            return string.Join(", ", lista.Take(lista.Count - 1)) + " y " + lista[lista.Count - 1];
        }
    }
}
