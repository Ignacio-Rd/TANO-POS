using System;
using System.Collections.Generic;
using System.Linq;
using Dominio;

namespace Negocio_.Calculos
{
    // Qué hacer cuando el cajero elige un empleado en la pantalla principal.
    public enum AccionAlElegirCajero
    {
        IniciarTurno,       // no hay caja abierta: se abre un turno con este empleado
        YaEstaEnElTurno,    // ya atiende en el turno abierto: no hay nada que hacer
        CerrarYCambiar      // hay caja abierta con otros cajeros: hay que preguntar si se cierra antes de cambiar
    }

    // Reglas de empleados y turnos de caja, sin base de datos (las usan EmpleadoNegocio, TurnoCajaNegocio y la pantalla).
    // Cada validación devuelve el mensaje para el cajero, o null si está todo bien.
    public static class ReglasTurno
    {
        public const int LargoMaximoNombre = 100;

        // Quita los espacios de los extremos y deja uno solo entre palabras ("  Ana   María " -> "Ana María").
        public static string NormalizarNombre(string nombre)
        {
            if (string.IsNullOrWhiteSpace(nombre))
                return string.Empty;

            return string.Join(" ", nombre.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));
        }

        // Nombre obligatorio, con largo máximo y sin repetir otro empleado (sin distinguir mayúsculas).
        // idPropio: el empleado que se está editando (0 para uno nuevo), para no compararlo consigo mismo.
        public static string ValidarNombre(string nombre, IEnumerable<Empleado> existentes, int idPropio)
        {
            string limpio = NormalizarNombre(nombre);

            if (limpio.Length == 0)
                return "Escribí el nombre del empleado.";
            if (limpio.Length > LargoMaximoNombre)
                return "El nombre no puede tener más de " + LargoMaximoNombre + " letras.";

            bool repetido = (existentes ?? Enumerable.Empty<Empleado>())
                .Any(e => e.Id != idPropio && string.Equals(NormalizarNombre(e.Nombre), limpio, StringComparison.CurrentCultureIgnoreCase));
            if (repetido)
                return "Ya existe un empleado llamado \"" + limpio + "\".";

            return null;
        }

        public static AccionAlElegirCajero DecidirAlElegir(TurnoCaja turnoAbierto, int idEmpleado)
        {
            if (turnoAbierto == null || !turnoAbierto.Abierto)
                return AccionAlElegirCajero.IniciarTurno;

            if (turnoAbierto.Cajeros.Any(c => c.Id == idEmpleado))
                return AccionAlElegirCajero.YaEstaEnElTurno;

            return AccionAlElegirCajero.CerrarYCambiar;
        }

        // Para "Sumar al turno": tiene que haber un turno abierto, con lugar, y el empleado no puede estar ya.
        public static string ValidarSumarCajero(TurnoCaja turnoAbierto, Empleado empleado)
        {
            if (empleado == null)
                return "Elegí un empleado de la lista.";
            if (turnoAbierto == null || !turnoAbierto.Abierto)
                return "No hay una caja abierta. Elegí el cajero y confirmalo para iniciar el turno.";
            if (turnoAbierto.Cajeros.Any(c => c.Id == empleado.Id))
                return empleado.Nombre + " ya está en este turno.";

            return ValidarCantidad(turnoAbierto.Cajeros.Count);
        }

        // El turno ya tiene 'cajerosActuales': ¿entra uno más?
        public static string ValidarCantidad(int cajerosActuales)
        {
            if (cajerosActuales >= TurnoCaja.MaximoCajeros)
                return "En un turno pueden atender hasta " + TurnoCaja.MaximoCajeros + " cajeros. " +
                       "Para que entre otro, cerrá la caja.";

            return null;
        }
    }
}
