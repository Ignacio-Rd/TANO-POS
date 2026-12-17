using System.Drawing;

namespace TPFinalNivel2_RuizDiaz.Informes
{
    // Bloque que va al final de los informes impresos para que los firme un responsable:
    //
    //   CONTROLADO POR EL RESPONSABLE
    //
    //   ____________________     ________________     __________
    //   Firma del responsable       Aclaración           Fecha
    //
    // Lo usan el cierre de caja y el informe de artículos. Las medidas están en las unidades de la hoja (centésimas de pulgada).
    public static class FirmaResponsable
    {
        private const float EspacioParaFirmar = 55f;   // lugar en blanco sobre las líneas
        private const float Separacion = 30f;          // entre una línea y la siguiente

        // Alto total del bloque, para saber si entra en lo que queda de la hoja.
        public static float Alto(Graphics g, Font fuente)
        {
            using (var titulo = new Font(fuente, FontStyle.Bold))
                return titulo.GetHeight(g) + EspacioParaFirmar + 6 + fuente.GetHeight(g) + 4;
        }

        // Dibuja el bloque a partir de (x, y) ocupando 'ancho'. Devuelve la 'y' donde termina.
        public static float Dibujar(Graphics g, float x, float y, float ancho, Font fuente)
        {
            float yLinea;
            using (var titulo = new Font(fuente, FontStyle.Bold))
            {
                g.DrawString("CONTROLADO POR EL RESPONSABLE", titulo, Brushes.Black, x, y);
                yLinea = y + titulo.GetHeight(g) + EspacioParaFirmar;
            }
            float util = ancho - 2 * Separacion;
            float[] anchos = { util * 0.42f, util * 0.36f, util * 0.22f };
            string[] textos = { "Firma del responsable", "Aclaración", "Fecha" };

            using (var lapiz = new Pen(Color.Black, 1f))
            using (var centro = new StringFormat { Alignment = StringAlignment.Center })
            {
                float xi = x;
                for (int i = 0; i < anchos.Length; i++)
                {
                    g.DrawLine(lapiz, xi, yLinea, xi + anchos[i], yLinea);
                    g.DrawString(textos[i], fuente, Brushes.Black,
                                 new RectangleF(xi, yLinea + 6, anchos[i], fuente.GetHeight(g) + 2), centro);
                    xi += anchos[i] + Separacion;
                }
            }

            return yLinea + 6 + fuente.GetHeight(g) + 4;
        }
    }
}
