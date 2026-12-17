using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using Dominio;
using TPFinalNivel2_RuizDiaz.Diseno;

namespace TPFinalNivel2_RuizDiaz.Informes
{
    // Dibuja el "Informe de artículos" (del período elegido) en hojas A4 (impresora común, no ticketera): título, período, tabla con encabezado
    // repetido en cada hoja, totales al final y número de página. Imprime exactamente lo que se ve en pantalla.
    public class ImpresionInformeArticulos
    {
        private static readonly string[] Titulos = { "Código", "Nombre", "Descripción", "Cant. vendida", "Stock actual" };
        private static readonly float[] Proporciones = { 0.15f, 0.25f, 0.32f, 0.14f, 0.14f };
        private static readonly bool[] AlaDerecha = { false, false, false, true, true };

        private readonly List<ArticuloVendido> _articulos;
        private readonly DateTime _desde;
        private readonly DateTime _hasta;
        private readonly DateTime _emitido;

        private int _siguiente;     // próxima fila a imprimir
        private int _pagina;
        private bool _totalesImpresos;

        public ImpresionInformeArticulos(IEnumerable<ArticuloVendido> articulos, DateTime desde, DateTime hasta, DateTime emitido)
        {
            _articulos = (articulos ?? Enumerable.Empty<ArticuloVendido>()).ToList();
            _desde = desde;
            _hasta = hasta;
            _emitido = emitido;
        }

        public int Paginas { get { return _pagina; } }
        public int FilasImpresas { get { return _siguiente; } }

        public PrintDocument CrearDocumento(string impresora)
        {
            var documento = new PrintDocument { DocumentName = "Informe de artículos " + _emitido.ToString("dd-MM-yyyy HH.mm") };
            if (!string.IsNullOrWhiteSpace(impresora))
            {
                documento.PrinterSettings.PrinterName = impresora;
                if (!documento.PrinterSettings.IsValid)
                    documento.PrinterSettings = new PrinterSettings();   // la configurada no existe: la predeterminada de Windows
            }

            documento.DefaultPageSettings.Landscape = false;
            documento.DefaultPageSettings.Margins = new Margins(50, 50, 50, 50);   // media pulgada
            foreach (PaperSize papel in documento.PrinterSettings.PaperSizes)
            {
                if (papel.Kind == PaperKind.A4)
                {
                    documento.DefaultPageSettings.PaperSize = papel;
                    break;
                }
            }

            // La vista previa dibuja las hojas y después "Imprimir" las vuelve a dibujar: se arranca de cero cada vez.
            documento.BeginPrint += (s, e) => Reiniciar();
            documento.PrintPage += (s, e) => DibujarPagina(e);
            return documento;
        }

        public void Reiniciar()
        {
            _siguiente = 0;
            _pagina = 0;
            _totalesImpresos = false;
        }

        public void DibujarPagina(PrintPageEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle area = e.MarginBounds;
            _pagina++;
            int inicio = _siguiente;

            Font titulo = Tema.Fuente(14f, true);
            Font normal = Tema.Fuente(9f);
            Font negrita = Tema.Fuente(9f, true);
            Font chica = Tema.Fuente(8f);

            float altoFila = normal.GetHeight(g) + 8;
            float altoPie = chica.GetHeight(g) + 6;
            float limite = area.Bottom - altoPie - 4;
            float y = area.Top;

            using (var lapiz = new Pen(Color.Gray, 1f))
            using (var formato = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter, LineAlignment = StringAlignment.Center })
            {
                // Encabezado del informe (completo en la primera hoja, abreviado en las siguientes)
                if (_pagina == 1)
                {
                    g.DrawString("Informe de artículos", titulo, Brushes.Black, area.Left, y);
                    y += titulo.GetHeight(g) + 4;
                    g.DrawString("Artículos vendidos del " + _desde.ToString("dd/MM/yyyy HH:mm") +
                                 " al " + _hasta.ToString("dd/MM/yyyy HH:mm") + ". Incluye las ventas fiadas.",
                                 normal, Brushes.Black, area.Left, y);
                    y += normal.GetHeight(g) + 2;
                    g.DrawString("Emitido el " + _emitido.ToString("dd/MM/yyyy HH:mm") + ". Ordenado por nombre.",
                                 chica, Brushes.DimGray, area.Left, y);
                    y += chica.GetHeight(g) + 12;
                }
                else
                {
                    g.DrawString("Informe de artículos (continuación) — del " + _desde.ToString("dd/MM/yyyy HH:mm") +
                                 " al " + _hasta.ToString("dd/MM/yyyy HH:mm"), negrita, Brushes.Black, area.Left, y);
                    y += negrita.GetHeight(g) + 10;
                }

                float[] anchos = Proporciones.Select(p => p * area.Width).ToArray();

                if (_articulos.Count == 0)
                {
                    g.DrawString("No se vendió ningún artículo en el período.", normal, Brushes.Black, area.Left, y);
                    FirmaResponsable.Dibujar(g, area.Left, y + normal.GetHeight(g) + 30, area.Width, normal);
                    _totalesImpresos = true;
                }
                else if (_siguiente < _articulos.Count)
                {
                    // Encabezado de la tabla
                    using (var fondo = new SolidBrush(Color.FromArgb(235, 235, 235)))
                        g.FillRectangle(fondo, area.Left, y, area.Width, altoFila);
                    DibujarFila(g, Titulos, anchos, area.Left, y, altoFila, negrita, formato);
                    y += altoFila;
                    g.DrawLine(lapiz, area.Left, y, area.Right, y);

                    // Filas: las que entren en esta hoja. Si no entra ni una (hoja o márgenes absurdos), se corta
                    // para no pedir hojas sin fin.
                    if (y + altoFila > limite)
                        _totalesImpresos = true;

                    while (_siguiente < _articulos.Count && y + altoFila <= limite)
                    {
                        ArticuloVendido a = _articulos[_siguiente];
                        if (_siguiente % 2 == 1)
                        {
                            using (var alterna = new SolidBrush(Color.FromArgb(246, 246, 246)))
                                g.FillRectangle(alterna, area.Left, y, area.Width, altoFila);
                        }

                        string[] celdas = { a.Codigo, a.Nombre, a.Descripcion, a.CantidadVendida.ToString("N0"), a.StockActual.ToString("N0") };
                        DibujarFila(g, celdas, anchos, area.Left, y, altoFila, a.StockActual <= 0 ? negrita : normal, formato);
                        y += altoFila;
                        _siguiente++;
                    }
                }

                // Totales y firma del responsable, cuando ya salieron todas las filas y hay lugar en esta hoja (si no, van juntos
                // en una hoja más: la firma no queda sola, separada de lo que se firma)
                float altoFirma = FirmaResponsable.Alto(g, normal);
                if (!_totalesImpresos && _siguiente >= _articulos.Count && (y + altoFila * 2 + 30 + altoFirma <= limite || inicio >= _articulos.Count))
                {
                    g.DrawLine(lapiz, area.Left, y, area.Right, y);
                    y += 6;
                    int unidades = _articulos.Sum(x => x.CantidadVendida);
                    g.DrawString("Artículos distintos: " + _articulos.Count + "     Unidades vendidas: " + unidades.ToString("N0"),
                                 negrita, Brushes.Black, area.Left, y);
                    y += negrita.GetHeight(g) + 4;
                    if (_articulos.Any(x => x.StockActual <= 0))
                        g.DrawString("En negrita: artículos con stock en cero o negativo.", chica, Brushes.DimGray, area.Left, y);

                    y += chica.GetHeight(g) + 30;
                    FirmaResponsable.Dibujar(g, area.Left, y, area.Width, normal);
                    _totalesImpresos = true;
                }

                // Pie
                float yPie = area.Bottom - altoPie + 4;
                g.DrawLine(lapiz, area.Left, yPie - 4, area.Right, yPie - 4);
                g.DrawString("TANO POS — Informe de artículos", chica, Brushes.Gray, area.Left, yPie);
                string pagina = "Página " + _pagina;
                SizeF medida = g.MeasureString(pagina, chica);
                g.DrawString(pagina, chica, Brushes.Gray, area.Right - medida.Width, yPie);
            }

            e.HasMorePages = !_totalesImpresos;
        }

        private static void DibujarFila(Graphics g, string[] textos, float[] anchos, float x, float y, float alto, Font fuente, StringFormat formato)
        {
            for (int i = 0; i < textos.Length; i++)
            {
                var celda = new RectangleF(x + 4, y, anchos[i] - 8, alto);
                formato.Alignment = AlaDerecha[i] ? StringAlignment.Far : StringAlignment.Near;
                g.DrawString(textos[i] ?? "", fuente, Brushes.Black, celda, formato);
                x += anchos[i];
            }
        }
    }
}
