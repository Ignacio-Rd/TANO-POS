using System;

namespace Negocios
{
    // Los tres datos de un artículo que se pueden cambiar directamente en la grilla de la pantalla Artículos.
    public enum CampoEdicionRapida
    {
        PrecioCosto,
        PrecioVenta,
        Stock
    }

    public enum EstadoEdicionRapida
    {
        // Se guardó el valor nuevo.
        Guardado,
        // El valor nuevo es igual al que ya estaba: no se escribió nada.
        SinCambios,
        // Mientras la grilla estaba abierta, el valor cambió en la base (una venta descontó stock, otra pantalla cambió el precio...).
        // No se pisa nada: ValorActual trae lo que hay ahora para mostrarlo.
        CambiadoEnOtraPantalla,
        // El artículo ya no existe (lo borraron desde otra pantalla).
        NoExiste
    }

    public sealed class ResultadoEdicionRapida
    {
        public ResultadoEdicionRapida(EstadoEdicionRapida estado, decimal valorActual)
        {
            Estado = estado;
            ValorActual = valorActual;
        }

        public EstadoEdicionRapida Estado { get; private set; }

        // Lo que quedó guardado en la base después de la operación (0 si el artículo no existe).
        public decimal ValorActual { get; private set; }
    }

    // Reglas de los valores que se pueden guardar desde la edición rápida. Las usa la pantalla para avisar antes de guardar
    // y ArticuloNegocio para no escribir nunca un valor fuera de rango aunque lo llame otro código.
    public static class ReglasEdicionRapida
    {
        // Mismo tope que usan las pantallas para importes (LectorNumerico.MontoMaximo).
        public const decimal PrecioMaximo = 1000000000000m;

        // Los precios se guardan con 2 decimales, igual que en Agregar / Modificar.
        public static decimal RedondearPrecio(decimal valor)
        {
            return Math.Round(valor, 2, MidpointRounding.AwayFromZero);
        }

        // Null si el precio se puede guardar; si no, el motivo para mostrar.
        public static string ErrorDePrecio(decimal valor)
        {
            if (valor < 0)
                return "El precio no puede ser negativo.";
            if (valor > PrecioMaximo)
                return "El precio es demasiado grande.";
            return null;
        }

        public static string ErrorDeStock(int valor)
        {
            if (valor < 0)
                return "El stock no puede ser negativo.";
            return null;
        }

        public static string Nombre(CampoEdicionRapida campo)
        {
            switch (campo)
            {
                case CampoEdicionRapida.PrecioCosto: return "precio de costo";
                case CampoEdicionRapida.PrecioVenta: return "precio de venta";
                default: return "stock";
            }
        }
    }
}
