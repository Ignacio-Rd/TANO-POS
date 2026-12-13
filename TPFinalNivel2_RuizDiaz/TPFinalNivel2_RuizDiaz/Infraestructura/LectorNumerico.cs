using System.Globalization;
using System.Text.RegularExpressions;

namespace TPFinalNivel2_RuizDiaz.Infraestructura
{
    // Lee los números que se escriben en las pantallas, siempre igual, sin depender de la configuración regional de Windows.
    //
    // Antes cada pantalla usaba decimal.Parse / TryParse con la cultura de la computadora: en español, el punto es separador
    // de miles, así que "10.50" se leía como 1050. Acá:
    //   - "10,50" y "10.50"           -> 10,5          (un solo separador, sea punto o coma, es decimal)
    //   - "1.250,50" y "1,250.50"     -> 1250,5        (con los dos, el último es el decimal y el otro separa miles)
    //   - "1.250.000" y "1,250,000"   -> 1250000       (un separador repetido en grupos de 3 es de miles)
    //   - cualquier otra cosa ("abc", "1,2,3", "12e3", vacío) se rechaza.
    // Ojo: "1.250" se lee como 1,25 (un solo separador es decimal); para mil doscientos cincuenta se escribe "1250".
    public static class LectorNumerico
    {
        // Tope para importes: evita que un número exagerado (o un pegado accidental) llegue a la base.
        public const decimal MontoMaximo = 1000000000000m;

        private static readonly Regex SinMiles = new Regex(@"^[+-]?(\d+[.,]?\d*|[.,]\d+)$", RegexOptions.Compiled);
        private static readonly Regex MilesConPunto = new Regex(@"^[+-]?\d{1,3}(\.\d{3})+(,\d+)?$", RegexOptions.Compiled);
        private static readonly Regex MilesConComa = new Regex(@"^[+-]?\d{1,3}(,\d{3})+(\.\d+)?$", RegexOptions.Compiled);
        private static readonly Regex SoloDigitos = new Regex(@"^\d+$", RegexOptions.Compiled);

        public static bool TryDecimal(string texto, out decimal valor)
        {
            valor = 0m;
            if (string.IsNullOrWhiteSpace(texto))
                return false;

            string t = texto.Trim();
            string normalizado;

            if (SinMiles.IsMatch(t))
                normalizado = t.Replace(',', '.');
            else if (MilesConPunto.IsMatch(t))
                normalizado = t.Replace(".", "").Replace(',', '.');
            else if (MilesConComa.IsMatch(t))
                normalizado = t.Replace(",", "");
            else
                return false;

            return decimal.TryParse(normalizado,
                                    NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                                    CultureInfo.InvariantCulture,
                                    out valor);
        }

        // Importe de dinero: mayor que cero y dentro del tope.
        public static bool TryMonto(string texto, out decimal monto)
        {
            return TryDecimal(texto, out monto) && monto > 0 && monto <= MontoMaximo;
        }

        // Importe que puede ser cero (por ejemplo "no se pagó nada todavía"): de cero al tope.
        public static bool TryMontoOCero(string texto, out decimal monto)
        {
            return TryDecimal(texto, out monto) && monto >= 0 && monto <= MontoMaximo;
        }

        // Entero positivo o cero, solo dígitos (sin signos, espacios ni separadores).
        public static bool TryEntero(string texto, out int valor)
        {
            valor = 0;
            if (texto == null)
                return false;

            string t = texto.Trim();
            return SoloDigitos.IsMatch(t) &&
                   int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out valor);
        }
    }
}
