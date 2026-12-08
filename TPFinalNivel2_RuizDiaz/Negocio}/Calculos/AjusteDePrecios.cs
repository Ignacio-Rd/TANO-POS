using System;

namespace Negocio_.Calculos
{
    // Arma el UPDATE de precios para "Cambiar precios" (por código, marca o rubro).
    // Antes la misma tabla de tipos estaba copiada en tres clases y un tipo desconocido generaba SQL inválido.
    // Los precios se guardan siempre redondeados a 2 decimales (ROUND), así un aumento por porcentaje no deja centésimas sueltas.
    public static class AjusteDePrecios
    {
        public static string SentenciaUpdate(string tipoAjuste)
        {
            switch (tipoAjuste)
            {
                case "PORC_COSTOVENTA":
                    return "UPDATE Articulos SET PrecioCosto = ROUND(PrecioCosto * (1 + @val/100), 2), Precio = ROUND(Precio * (1 + @val/100), 2)";
                case "CIFRA_COSTOVENTA":
                    return "UPDATE Articulos SET PrecioCosto = ROUND(PrecioCosto + @val, 2), Precio = ROUND(Precio + @val, 2)";
                case "PORC_VENTA":
                    return "UPDATE Articulos SET Precio = ROUND(Precio * (1 + @val/100), 2)";
                case "CIFRA_VENTA":
                    return "UPDATE Articulos SET Precio = ROUND(Precio + @val, 2)";
                case "PORC_COSTO":
                    return "UPDATE Articulos SET PrecioCosto = ROUND(PrecioCosto * (1 + @val/100), 2)";
                case "CIFRA_COSTO":
                    return "UPDATE Articulos SET PrecioCosto = ROUND(PrecioCosto + @val, 2)";
                default:
                    throw new ArgumentException(
                        "Tipo de ajuste de precio desconocido: '" + tipoAjuste + "'.", nameof(tipoAjuste));
            }
        }
    }
}
