using System;
using System.Drawing;
using System.Windows.Forms;
using TPFinalNivel2_RuizDiaz.Diseno;

namespace TPFinalNivel2_RuizDiaz
{
    // Disposición del historial que se adapta al tamaño de la ventana. Antes los controles tenían posiciones fijas para
    // 1370x749: en una pantalla de 1366x768 (1366x728 útiles, o 1093x614 con la escala de Windows al 125 %) la ventana
    // quedaba con barras de desplazamiento y la mitad del detalle afuera.
    // Se reubican los mismos controles del diseñador, sin renombrarlos: los eventos y los atajos siguen igual.
    //   1. título + botones de navegación
    //   2. filtros (fecha, rango horario, ver todas, borrar); si no entran en una fila, bajan a la siguiente
    //   3. totales por medio de pago + total recaudado
    //   4. lista de ventas | detalle de la seleccionada (ocupa todo el alto que queda)
    public partial class Venta_Por_Venta
    {
        private const int Margen = 12;
        private const int Separacion = 8;

        private Button _btnVerEliminadas;
        private Panel _filaEncabezado;
        private FlowLayoutPanel _botonesNavegacion;
        private FlowLayoutPanel _filaFiltros;
        private Panel _filaTotales;
        private FlowLayoutPanel _recaudado;
        private TableLayoutPanel _filaListas;
        private Panel _lugarDelDetalle;

        private void AcomodarPantalla()
        {
            SuspendLayout();

            ArmarEncabezado();
            ArmarFiltros();
            ArmarTotales();
            ArmarListas();
            Controls.AddRange(new Control[] { _filaEncabezado, _filaFiltros, _filaTotales, _filaListas });

            // No más grande que lo que entra en una pantalla de 1366x768 al 125 % (y nunca con barras de desplazamiento:
            // todo se reacomoda al tamaño de la ventana).
            MinimumSize = new Size(880, 540);
            Resize += (s, e) => AcomodarFilas();
            // Al abrir, el foco va a la lista de ventas (se recorre con las flechas), no al primer botón.
            Load += (s, e) => { AutoScroll = false; AcomodarFilas(); ActiveControl = DgvVentas; };
            lblRecaudacionTotal.TextChanged += (s, e) => AcomodarFilas();

            ResumeLayout(false);
            AcomodarFilas();
        }

        // ---------- 1. Título y botones de navegación ----------

        private void ArmarEncabezado()
        {
            _filaEncabezado = new Panel { Name = "FilaEncabezado" };

            label1.AutoSize = false;
            label1.AutoEllipsis = true;
            label1.TextAlign = ContentAlignment.MiddleLeft;
            label1.Font = Tema.Fuente(16f, true);

            _botonesNavegacion = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            foreach (Button b in new[] { Buscar_Articulo, BtnFrmFiados, button1, _btnVerEliminadas })
            {
                AjustarBoton(b, 10f);
                b.Margin = new Padding(Separacion, 0, 0, 0);
                _botonesNavegacion.Controls.Add(b);
            }

            _filaEncabezado.Controls.Add(label1);
            _filaEncabezado.Controls.Add(_botonesNavegacion);
        }

        // ---------- 2. Filtros ----------

        private void ArmarFiltros()
        {
            _filaFiltros = new FlowLayoutPanel { Name = "FilaFiltros", WrapContents = true, Padding = new Padding(0), Margin = new Padding(0) };

            AcomodarGrupoFecha();
            AcomodarGrupoRango();

            AjustarBoton(BtnVolverVenta, 9.5f);
            AjustarBoton(BtnBorrarVenta, 9.5f);
            var acciones = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Padding = new Padding(0),
                // a la altura de los controles de adentro de los recuadros
                Margin = new Padding(0, Math.Max(0, groupBox2.Height - BtnVolverVenta.Height - 10), 0, 0)
            };
            BtnVolverVenta.Margin = new Padding(0, 0, Separacion, 0);
            BtnBorrarVenta.Margin = new Padding(0);
            acciones.Controls.Add(BtnVolverVenta);
            acciones.Controls.Add(BtnBorrarVenta);

            groupBox1.Margin = new Padding(0, 0, Separacion, Separacion);
            groupBox2.Margin = new Padding(0, 0, Separacion, Separacion);
            _filaFiltros.Controls.Add(groupBox1);
            _filaFiltros.Controls.Add(groupBox2);
            _filaFiltros.Controls.Add(acciones);
        }

        // FECHA: [fecha] [FILTRAR]
        private void AcomodarGrupoFecha()
        {
            int arriba = AltoDeTitulo(groupBox1);
            AjustarBoton(BtnFiltrarFecha, 9.5f);
            int alto = Math.Max(DtpFiltro.Height, BtnFiltrarFecha.Height);

            int x = Colocar(DtpFiltro, 10, arriba, alto, Separacion);
            x = Colocar(BtnFiltrarFecha, x, arriba, alto, 0);
            groupBox1.Size = new Size(x + 10, arriba + alto + 10);
        }

        // RANGO HORARIO: DESDE [00:00] HS  HASTA [23:59] HS  [FILTRAR RANGO]
        private void AcomodarGrupoRango()
        {
            int arriba = AltoDeTitulo(groupBox2);
            AjustarBoton(FiltroRango, 9.5f);
            foreach (DateTimePicker hora in new[] { DtpHoraInicio, DtpHoraFin })
                hora.Width = TextRenderer.MeasureText("00:00", hora.Font).Width + 46;   // + flechitas
            foreach (Label etiqueta in new[] { label4, label5 })
                etiqueta.AutoSize = true;
            // Los "HS" después de cada hora no hacen falta (el título ya dice RANGO HORARIO) y sin ellos los filtros
            // entran en una sola fila en una pantalla de 1366x768 al 125 %.
            label2.Visible = false;
            label3.Visible = false;
            int alto = Math.Max(DtpHoraInicio.Height, FiltroRango.Height);

            int x = Colocar(label4, 10, arriba, alto, 6);
            x = Colocar(DtpHoraInicio, x, arriba, alto, 16);
            x = Colocar(label5, x, arriba, alto, 6);
            x = Colocar(DtpHoraFin, x, arriba, alto, 16);
            x = Colocar(FiltroRango, x, arriba, alto, 0);
            groupBox2.Size = new Size(x + 10, arriba + alto + 10);
        }

        // ---------- 3. Totales ----------

        private void ArmarTotales()
        {
            _filaTotales = new Panel { Name = "FilaTotales" };

            _panelDesglose.FlowDirection = FlowDirection.LeftToRight;
            _panelDesglose.WrapContents = true;
            _panelDesglose.AutoScroll = false;
            _panelDesglose.Margin = new Padding(0);

            RecaudacionTotal.AutoSize = true;
            RecaudacionTotal.Font = Tema.Fuente(10f);
            RecaudacionTotal.Margin = new Padding(0);
            lblRecaudacionTotal.AutoSize = true;
            lblRecaudacionTotal.Font = Tema.Fuente(12f, true);
            lblRecaudacionTotal.Margin = new Padding(0, 2, 0, 0);
            _recaudado = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(0),
                Margin = new Padding(0)
            };
            _recaudado.Controls.Add(RecaudacionTotal);
            _recaudado.Controls.Add(lblRecaudacionTotal);

            _filaTotales.Controls.Add(_panelDesglose);
            _filaTotales.Controls.Add(_recaudado);
        }

        // ---------- 4. Lista de ventas y detalle ----------

        private void ArmarListas()
        {
            _filaListas = new TableLayoutPanel { Name = "FilaListas", ColumnCount = 2, RowCount = 1, Padding = new Padding(0), Margin = new Padding(0) };
            _filaListas.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57));
            _filaListas.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43));
            _filaListas.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            DgvVentas.Dock = DockStyle.Fill;
            DgvVentas.Margin = new Padding(0, 0, Separacion + 4, 0);

            // Detalle: el título arriba y, debajo, la lista de productos o el recuadro del cobro (uno u otro); en una venta
            // fiada, la franja del resumen ocupa la parte de arriba y la lista de productos el resto.
            var zonaDetalle = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
            label6.AutoSize = false;
            label6.Dock = DockStyle.Top;
            label6.TextAlign = ContentAlignment.BottomLeft;
            label6.Height = TextRenderer.MeasureText("(DETALLE)", label6.Font).Height + 6;

            _lugarDelDetalle = new Panel { Dock = DockStyle.Fill };
            _resumenFiado.Dock = DockStyle.Top;
            DGVVentas_Agrupadas.Dock = DockStyle.Fill;
            DGVVentas_Agrupadas.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _panelCobro.Dock = DockStyle.Fill;
            // Al acoplar, el control de más atrás se ubica primero: la franja (arriba) va atrás y las que llenan, adelante.
            _lugarDelDetalle.Controls.Add(_resumenFiado);
            _lugarDelDetalle.Controls.Add(DGVVentas_Agrupadas);
            _lugarDelDetalle.Controls.Add(_panelCobro);
            _resumenFiado.SendToBack();

            zonaDetalle.Controls.Add(label6);
            zonaDetalle.Controls.Add(_lugarDelDetalle);
            _lugarDelDetalle.BringToFront();

            _filaListas.Controls.Add(DgvVentas, 0, 0);
            _filaListas.Controls.Add(zonaDetalle, 1, 0);
        }

        // ---------- Ubicación de las filas según el tamaño de la ventana ----------

        private void AcomodarFilas()
        {
            if (_filaListas == null)
                return;

            int ancho = ClientSize.Width - 2 * Margen;
            if (ancho < 200)
                return;
            int y = 8;

            // 1. Encabezado: los botones a la derecha; el título usa lo que sobra (con "..." si no entra).
            Size botones = _botonesNavegacion.PreferredSize;
            int altoTitulo = TextRenderer.MeasureText(label1.Text, label1.Font).Height;
            int altoEncabezado = Math.Max(botones.Height, altoTitulo);
            _filaEncabezado.SetBounds(Margen, y, ancho, altoEncabezado);
            _botonesNavegacion.SetBounds(Math.Max(0, ancho - botones.Width), (altoEncabezado - botones.Height) / 2, botones.Width, botones.Height);
            label1.SetBounds(0, 0, Math.Max(0, _botonesNavegacion.Left - Separacion), altoEncabezado);
            y += altoEncabezado + Separacion;

            // 2. Filtros: ocupan una fila o dos, según lo que entre.
            int altoFiltros = _filaFiltros.GetPreferredSize(new Size(ancho, 0)).Height;
            _filaFiltros.SetBounds(Margen, y, ancho, altoFiltros);
            y += altoFiltros;

            // 3. Totales: el recaudado a la derecha; los medios de pago en una fila (o dos si hay muchos).
            Size recaudado = _recaudado.PreferredSize;
            int anchoDesglose = Math.Max(100, ancho - recaudado.Width - 3 * Separacion);
            int altoDesglose = _panelDesglose.GetPreferredSize(new Size(anchoDesglose, 0)).Height;
            int altoTotales = Math.Max(altoDesglose, recaudado.Height);
            _filaTotales.SetBounds(Margen, y, ancho, altoTotales);
            _panelDesglose.SetBounds(0, 0, anchoDesglose, altoTotales);
            _recaudado.SetBounds(ancho - recaudado.Width, 0, recaudado.Width, recaudado.Height);
            y += altoTotales + Separacion;

            // 4. Listas: todo el resto.
            _filaListas.SetBounds(Margen, y, ancho, Math.Max(120, ClientSize.Height - Margen - y));
        }

        // ---------- Ayudas ----------

        // Tamaño del botón según su texto, con una tipografía pareja para todos los de la misma fila.
        private static void AjustarBoton(Button boton, float puntos)
        {
            boton.AutoSize = false;
            boton.Font = Tema.Fuente(puntos, true);
            Size texto = TextRenderer.MeasureText(boton.Text, boton.Font);
            boton.Size = new Size(texto.Width + 28, Math.Max(30, texto.Height + 14));
        }

        private static int AltoDeTitulo(GroupBox grupo)
        {
            return TextRenderer.MeasureText("X", grupo.Font).Height + 6;
        }

        // Ubica el control centrado en el renglón y devuelve dónde empieza el siguiente.
        private static int Colocar(Control control, int x, int arriba, int altoRenglon, int separacion)
        {
            control.Location = new Point(x, arriba + (altoRenglon - control.Height) / 2);
            return control.Right + separacion;
        }
    }
}
