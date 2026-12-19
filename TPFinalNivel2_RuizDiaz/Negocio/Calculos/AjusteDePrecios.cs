using System;

namespace Negocio_.Calculos
{
    public enum TipoAjustePrecio
    {
        PorcentajeCostoYVenta,
        CifraCostoYVenta,
        PorcentajeVenta,
        CifraVenta,
        PorcentajeCosto,
        CifraCosto
    }

    public class PreciosAjustados
    {
        public decimal Costo { get; set; }
        public decimal? Precio { get; set; }
    }

    // Arma el UPDATE de precios para "Cambiar precios" (por código, marca o rubro).
    // Antes la misma tabla de tipos estaba copiada en tres clases y un tipo desconocido generaba SQL inválido.
    // Los precios se guardan siempre redondeados a 2 decimales (ROUND), así un aumento por porcentaje no deja centésimas sueltas.
    public static class AjusteDePrecios
    {
        // Los radio buttons de la pantalla y la tabla AJUSTES_PRECIOS guardan el tipo como texto: este es el único punto de conversión.
        public static TipoAjustePrecio Parsear(string tipoAjuste)
        {
            switch (tipoAjuste)
            {
                case "PORC_COSTOVENTA": return TipoAjustePrecio.PorcentajeCostoYVenta;
                case "CIFRA_COSTOVENTA": return TipoAjustePrecio.CifraCostoYVenta;
                case "PORC_VENTA": return TipoAjustePrecio.PorcentajeVenta;
                case "CIFRA_VENTA": return TipoAjustePrecio.CifraVenta;
                case "PORC_COSTO": return TipoAjustePrecio.PorcentajeCosto;
                case "CIFRA_COSTO": return TipoAjustePrecio.CifraCosto;
                default:
                    throw new ArgumentException(
                        "Tipo de ajuste de precio desconocido: '" + tipoAjuste + "'.", nameof(tipoAjuste));
            }
        }

        // Cuenta en memoria lo mismo que hace SentenciaUpdate en SQL Server, para mostrar los precios nuevos ANTES de aplicar:
        // ROUND(x, 2) de SQL redondea las mitades alejándose del cero (AwayFromZero). Un precio NULL sigue siendo NULL.
        public static PreciosAjustados Calcular(TipoAjustePrecio tipoAjuste, decimal valor, decimal costo, decimal? precio)
        {
            bool tocaCosto, tocaPrecio, porcentaje;
            switch (tipoAjuste)
            {
                case TipoAjustePrecio.PorcentajeCostoYVenta: tocaCosto = true; tocaPrecio = true; porcentaje = true; break;
                case TipoAjustePrecio.CifraCostoYVenta: tocaCosto = true; tocaPrecio = true; porcentaje = false; break;
                case TipoAjustePrecio.PorcentajeVenta: tocaCosto = false; tocaPrecio = true; porcentaje = true; break;
                case TipoAjustePrecio.CifraVenta: tocaCosto = false; tocaPrecio = true; porcentaje = false; break;
                case TipoAjustePrecio.PorcentajeCosto: tocaCosto = true; tocaPrecio = false; porcentaje = true; break;
                case TipoAjustePrecio.CifraCosto: tocaCosto = true; tocaPrecio = false; porcentaje = false; break;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(tipoAjuste), tipoAjuste, "Tipo de ajuste de precio desconocido.");
            }

            Func<decimal, decimal> ajustar = x => Math.Round(
                porcentaje ? x * (1 + valor / 100m) : x + valor, 2, MidpointRounding.AwayFromZero);

            return new PreciosAjustados
            {
                Costo = tocaCosto ? ajustar(costo) : costo,
                Precio = tocaPrecio && precio.HasValue ? ajustar(precio.Value) : precio
            };
        }

        public static string SentenciaUpdate(string tipoAjuste)
        {
            return SentenciaUpdate(Parsear(tipoAjuste));
        }

        public static string SentenciaUpdate(TipoAjustePrecio tipoAjuste)
        {
            switch (tipoAjuste)
            {
                case TipoAjustePrecio.PorcentajeCostoYVenta:
                    return "UPDATE Articulos SET PrecioCosto = ROUND(PrecioCosto * (1 + @val/100), 2), Precio = ROUND(Precio * (1 + @val/100), 2)";
                case TipoAjustePrecio.CifraCostoYVenta:
                    return "UPDATE Articulos SET PrecioCosto = ROUND(PrecioCosto + @val, 2), Precio = ROUND(Precio + @val, 2)";
                case TipoAjustePrecio.PorcentajeVenta:
                    return "UPDATE Articulos SET Precio = ROUND(Precio * (1 + @val/100), 2)";
                case TipoAjustePrecio.CifraVenta:
                    return "UPDATE Articulos SET Precio = ROUND(Precio + @val, 2)";
                case TipoAjustePrecio.PorcentajeCosto:
                    return "UPDATE Articulos SET PrecioCosto = ROUND(PrecioCosto * (1 + @val/100), 2)";
                case TipoAjustePrecio.CifraCosto:
                    return "UPDATE Articulos SET PrecioCosto = ROUND(PrecioCosto + @val, 2)";
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(tipoAjuste), tipoAjuste, "Tipo de ajuste de precio desconocido.");
            }
        }
    }
} 