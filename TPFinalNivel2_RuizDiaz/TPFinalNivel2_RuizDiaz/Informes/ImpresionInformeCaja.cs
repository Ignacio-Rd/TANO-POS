using System;
using System.Drawing;
using System.Drawing.Printing;
using Dominio;

namespace TPFinalNivel2_RuizDiaz.Informes
{
    // Dibuja el informe de caja (fondos por medio de pago) en hojas comunes. Es el ÚNICO lugar con ese dibujo:
    // lo usan "Ver informe de fondos" (vista previa e impresión), "Ver en pantalla" y el cierre de caja del turno.
    //
    // Secciones: I. efectivo, II. otros medios, III. fiados, IV. recaudado por medio, total general y firma.
    // No incluye el fondo inicial de los métodos de pago: muestra solo lo que se movió en el período.
    // Con turno (ParaTurno) el encabezado muestra el número de turno, la franja exacta (con segundos) y los cajeros.
    public class ImpresionInformeCaja
    {
        private const int Margen = 60;

        private readonly InformeCaja _info;
        private readonly DateTime _desde;
        private readonly DateTime _hasta;
        private readonly DateTime _emitido;
        private readonly int? _numeroTurno;
        private readonly string _cajeros;

        // Estado de la paginación: se reinicia en cada BeginPrint (la vista previa dibuja y después "Imprimir" dibuja de nuevo).
        private int _paginaActual;
        private int _seccionActual;   // 0 = efectivo, 1 = digitales, 2 = fiados, 3 = por medio, 4 = total y firma, 5 = terminado
        private int _metodoActual;    // método de la sección II donde quedó la hoja anterior

        public ImpresionInformeCaja(InformeCaja info, DateTime desde, DateTime hasta)
            : this(info, desde, hasta, null, null, DateTime.Now)
        {
        }

        private ImpresionInformeCaja(InformeCaja info, DateTime desde, DateTime hasta, int? numeroTurno, string cajeros, DateTime emitido)
        {
            if (info == null)
                throw new ArgumentNullException(nameof(info));

            _info = info;
            _desde = desde;
            _hasta = hasta;
            _numeroTurno = numeroTurno;
            _cajeros = cajeros;
            _emitido = emitido;
            Reiniciar();
        }

        // Informe del cierre de un turno: franja [inicio, cierre] y los cajeros que atendieron.
        public static ImpresionInformeCaja ParaTurno(InformeCaja info, TurnoCaja turno)
        {
            if (turno == null)
                throw new ArgumentNullException(nameof(turno));
            if (!turno.FechaHoraCierre.HasValue)
                throw new InvalidOperationException("El turno todavía no está cerrado.");

            return new ImpresionInformeCaja(info, turno.FechaHoraInicio, turno.FechaHoraCierre.Value,
                                            turno.Id, turno.NombresCajeros, DateTime.Now);
        }

        public string Titulo
        {
            get { return _numeroTurno.HasValue ? "CIERRE DE CAJA - TURNO N° " + _numeroTurno.Value : "REPORTE DE CIERRE DE CAJA"; }
        }

        public string NombreDocumento
        {
            get { return (_numeroTurno.HasValue ? "Cierre de caja turno " + _numeroTurno.Value : "Informe de caja") + " " + _emitido.ToString("dd-MM-yyyy HH.mm"); }
        }

        // Cantidad de hojas que salieron en la última pasada.
        public int Paginas
        {
            get { return _seccionActual == 5 ? _paginaActual : 0; }
        }

        // Conecta el dibujo a un documento (de la vista previa, del visor en pantalla o de la impresión directa).
        // No cambia DocumentName: ServicioImpresion busca el trabajo en la cola por el nombre que le pone él.
        public void Enganchar(PrintDocument documento)
        {
            documento.BeginPrint += (s, e) => Reiniciar();
            documento.PrintPage += (s, e) => DibujarPagina(e);
        }

        public void Reiniciar()
        {
            _paginaActual = 1;
            _seccionActual = 0;
            _metodoActual = 0;
        }

        public void DibujarPagina(PrintPageEventArgs e)
        {
            if (_seccionActual == 5)
            {
                e.HasMorePages = false;
                return;
            }

            using (var fTit = new Font("Arial", 18, FontStyle.Bold))
            using (var fSub = new Font("Arial", 14, FontStyle.Bold))
            using (var fReg = new Font("Arial", 12))
            using (var fSmall = new Font("Arial", 10, FontStyle.Italic))
            using (var centro = new StringFormat { Alignment = StringAlignment.Center })
            using (var derecha = new StringFormat { Alignment = StringAlignment.Far })   // montos pegados al borde derecho
            {
                var hoja = new Hoja(this, e, fTit, fSub, fReg, fSmall, centro, derecha);
                hoja.Dibujar();
            }
        }

        // Lo que se dibuja en UNA hoja. Separado para no pasar diez parámetros a cada sección.
        private sealed class Hoja
        {
            private readonly ImpresionInformeCaja _p;
            private readonly PrintPageEventArgs _e;
            private readonly Graphics _g;
            private readonly Font _fTit, _fSub, _fReg, _fSmall;
            private readonly StringFormat _centro, _derecha;
            private readonly int _x = Margen;
            private readonly int _anchoUtil;
            private readonly float _margenInf;
            private float _y = 50;

            public Hoja(ImpresionInformeCaja p, PrintPageEventArgs e, Font fTit, Font fSub, Font fReg, Font fSmall,
                        StringFormat centro, StringFormat derecha)
            {
                _p = p; _e = e; _g = e.Graphics;
                _fTit = fTit; _fSub = fSub; _fReg = fReg; _fSmall = fSmall;
                _centro = centro; _derecha = derecha;
                _anchoUtil = e.PageBounds.Width - 2 * Margen;
                _margenInf = e.PageBounds.Height - 80;
            }

            private InformeCaja Info { get { return _p._info; } }

            public void Dibujar()
            {
                if (_p._paginaActual == 1)
                    Encabezado();

                if (_p._seccionActual == 0 && !Efectivo()) return;
                if (_p._seccionActual == 1 && !Digitales()) return;
                if (_p._seccionActual == 2 && !Fiados()) return;
                if (_p._seccionActual == 3 && !PorMedio()) return;
                if (_p._seccionActual == 4 && !TotalYFirma()) return;

                Pie();
                _e.HasMorePages = _p._seccionActual < 5;
            }

            // Si lo que sigue no entra, cierra la hoja (pie + otra página) y devuelve true.
            private bool Cortar(float espacioRequerido)
            {
                if (_y + espacioRequerido <= _margenInf)
                    return false;

                Pie();
                _e.HasMorePages = true;
                _p._paginaActual++;
                return true;
            }

            private void Pie()
            {
                _g.DrawString("Informe emitido por el Sistema de Gestión de Ventas v1.0", _fSmall, Brushes.Gray, Margen, _e.PageBounds.Height - 60);
                _g.DrawString("Página " + _p._paginaActual, _fSmall, Brushes.Gray, _e.PageBounds.Width - 120, _e.PageBounds.Height - 60);
            }

            private void Monto(string texto, Font fuente, Brush pincel, float y)
            {
                _g.DrawString(texto, fuente, pincel, new RectangleF(_x, y, _anchoUtil - 10, fuente.GetHeight(_g) + 4), _derecha);
            }

            private void Encabezado()
            {
                float ancho = _e.PageBounds.Width;
                _g.DrawString(_p.Titulo, _fTit, Brushes.Black, new RectangleF(0, _y, ancho, 40), _centro); _y += 40;
                _g.DrawString("Generado el: " + _p._emitido.ToString("dd/MM/yyyy HH:mm"), _fSmall, Brushes.DarkGray,
                              new RectangleF(0, _y, ancho, 20), _centro); _y += 40;

                bool turno = _p._numeroTurno.HasValue;
                string formato = turno ? "dd/MM/yyyy HH:mm:ss" : "dd/MM/yyyy HH:mm";
                bool conCajeros = !string.IsNullOrEmpty(_p._cajeros);
                int alto = conCajeros ? 85 : 60;

                _g.DrawRectangle(Pens.Black, _x, (int)_y, _anchoUtil, alto);
                _g.DrawString(turno ? "TURNO DE CAJA" : "PERIODO CONSULTADO", _fSub, Brushes.Black, _x + 10, _y + 5);
                _g.DrawString("Desde: " + _p._desde.ToString(formato) + "   -   Hasta: " + _p._hasta.ToString(formato),
                              _fReg, Brushes.Black, _x + 10, _y + 30);
                if (conCajeros)
                    _g.DrawString("Cajero/s: " + _p._cajeros, _fReg, Brushes.Black,
                                  new RectangleF(_x + 10, _y + 55, _anchoUtil - 20, 25));
                _y += alto + 30;
            }

            // I. Efectivo: entradas, salidas y el neto del período (sin fondo inicial).
            private bool Efectivo()
            {
                if (Cortar(190)) return false;

                _g.DrawString("I. DISPONIBILIDAD EN EFECTIVO", _fSub, Brushes.DodgerBlue, _x, _y); _y += 30;
                _g.DrawLine(Pens.Gray, _x, (int)_y, _x + _anchoUtil, (int)_y); _y += 10;

                decimal entradaBruta = Info.EfectivoVentas + Info.PagosAProveedores + Info.GastosVariosEfectivo;
                _g.DrawString("Entradas (Ventas + Cobros):", _fReg, Brushes.Black, _x + 20, _y);
                Monto(entradaBruta.ToString("C2"), _fReg, Brushes.Black, _y); _y += 25;

                _g.DrawString("Salidas (Pagos Proveedores):", _fReg, Brushes.Red, _x + 20, _y);
                Monto("- " + Info.PagosAProveedores.ToString("C2"), _fReg, Brushes.Red, _y); _y += 25;

                _g.DrawString("Salidas (Gastos Varios):", _fReg, Brushes.Red, _x + 20, _y);
                Monto("- " + Info.GastosVariosEfectivo.ToString("C2"), _fReg, Brushes.Red, _y); _y += 30;

                _g.FillRectangle(Brushes.LightGray, _x, (int)_y, _anchoUtil, 30);
                _g.DrawString("TOTAL EFECTIVO NETO DEL PERÍODO:", _fSub, Brushes.Black, _x + 5, _y + 5);
                Monto(Info.EfectivoVentas.ToString("C2"), _fSub, Brushes.Black, _y + 5);
                _y += 55;

                // Las ventas pagadas con varios medios ya están sumadas a cada medio (la parte en efectivo está arriba).
                if (Info.VentasConPagoMixto > 0)
                {
                    _g.DrawString("Incluye la parte en efectivo de " + Info.VentasConPagoMixto + " venta(s) con pago mixto.",
                                  _fSmall, Brushes.DimGray, _x + 20, _y - 20);
                    _y += 15;
                }

                _p._seccionActual = 1;
                return true;
            }

            // II. Otros medios de pago, uno por bloque (puede seguir en la hoja siguiente).
            private bool Digitales()
            {
                if (_p._metodoActual == 0)
                {
                    if (Cortar(60)) return false;
                    _g.DrawString("II. OTROS MEDIOS DE PAGO (Bancarizado/Digital)", _fSub, Brushes.DarkGreen, _x, _y); _y += 30;
                    _g.DrawLine(Pens.Gray, _x, (int)_y, _x + _anchoUtil, (int)_y); _y += 10;
                }

                while (_p._metodoActual < Info.DesgloseMetodos.Count)
                {
                    MetodoResumen m = Info.DesgloseMetodos[_p._metodoActual];

                    float alturaBloque = 25 + 22 + 30 + 10;
                    if (m.PagosProveedores > 0) alturaBloque += 22;
                    if (m.GastosVarios > 0) alturaBloque += 22;
                    if (Cortar(alturaBloque)) return false;

                    _g.DrawString("► " + m.Nombre, _fSub, Brushes.DarkGreen, _x + 10, _y); _y += 25;

                    decimal entradaBruta = m.Total + m.PagosProveedores + m.GastosVarios;
                    _g.DrawString("    Entradas (Ventas + Cobros):", _fReg, Brushes.Black, _x + 20, _y);
                    Monto(entradaBruta.ToString("C2"), _fReg, Brushes.Black, _y); _y += 22;

                    if (m.PagosProveedores > 0)
                    {
                        _g.DrawString("    Salidas (Pagos Proveedores):", _fReg, Brushes.Red, _x + 20, _y);
                        Monto("- " + m.PagosProveedores.ToString("C2"), _fReg, Brushes.Red, _y); _y += 22;
                    }

                    if (m.GastosVarios > 0)
                    {
                        _g.DrawString("    Salidas (Gastos Varios):", _fReg, Brushes.Red, _x + 20, _y);
                        Monto("- " + m.GastosVarios.ToString("C2"), _fReg, Brushes.Red, _y); _y += 22;
                    }

                    Brush pincelNeto = m.Total < 0 ? Brushes.Red : Brushes.DarkGreen;
                    _g.DrawString("    Neto " + m.Nombre + ":", _fReg, pincelNeto, _x + 20, _y);
                    Monto(m.Total.ToString("C2"), _fReg, pincelNeto, _y); _y += 30;
                    _g.DrawLine(Pens.LightGray, _x + 20, (int)_y, _x + _anchoUtil - 20, (int)_y); _y += 10;

                    _p._metodoActual++;
                }

                if (Cortar(55)) return false;
                _g.FillRectangle(Brushes.LightGray, _x, (int)_y, _anchoUtil, 30);
                _g.DrawString("TOTAL MEDIOS DIGITALES (NETO):", _fSub, Brushes.Black, _x + 5, _y + 5);
                Monto(Info.TotalMediosDigitales.ToString("C2"), _fSub, Brushes.Black, _y + 5);
                _y += 45;

                _p._seccionActual = 2;
                return true;
            }

            // III. Fiados.
            private bool Fiados()
            {
                if (Cortar(175)) return false;

                _g.DrawString("III. RESUMEN DE FIADOS", _fSub, Brushes.DarkRed, _x, _y); _y += 30;
                _g.DrawLine(Pens.Gray, _x, (int)_y, _x + _anchoUtil, (int)_y); _y += 10;

                _g.DrawString("Cobranza a Deudores (Entradas):", _fReg, Brushes.Black, _x + 20, _y);
                Monto(Info.CobroDeudores.ToString("C2"), _fReg, Brushes.Black, _y); _y += 25;

                // Lo que entregaron al fiar ("PAGA AHORA"): ya está sumado en el efectivo y en cada medio de arriba.
                _g.DrawString("Entregado al fiar (ya sumado en su medio):", _fReg, Brushes.Black, _x + 20, _y);
                Monto(Info.EntregadoAlFiar.ToString("C2"), _fReg, Brushes.Black, _y); _y += 25;

                _g.DrawString("Ventas Fiadas (lo que quedó fiado):", _fReg, Brushes.Black, _x + 20, _y);
                Monto(Info.VentasFiadasNuevas.ToString("C2"), _fReg, Brushes.Black, _y); _y += 30;

                _g.DrawRectangle(Pens.Red, _x, (int)_y, _anchoUtil, 40);
                _g.DrawString("DEUDA TOTAL PENDIENTE DE CLIENTES:", _fSub, Brushes.Red, _x + 5, _y + 10);
                Monto(Info.SaldoHistorico.ToString("C2"), _fSub, Brushes.Red, _y + 10);
                _y += 70;

                _p._seccionActual = 3;
                return true;
            }

            // IV. Lo recaudado por cada medio (el total es el "TOTAL GENERAL RECAUDADO" que va debajo).
            private bool PorMedio()
            {
                float alto = 80 + (Info.DesgloseMetodos.Count + 1) * 25f + 10;
                if (Cortar(alto)) return false;

                _g.DrawString("IV. RECAUDADO POR MÉTODO DE PAGO", _fSub, Brushes.DarkSlateBlue, _x, _y); _y += 30;
                _g.DrawLine(Pens.Gray, _x, (int)_y, _x + _anchoUtil, (int)_y); _y += 10;

                _g.DrawString("Método", _fReg, Brushes.DarkSlateBlue, _x + 20, _y);
                Monto("Recaudado", _fReg, Brushes.DarkSlateBlue, _y);
                _y += 22;
                _g.DrawLine(Pens.LightGray, _x, (int)_y, _x + _anchoUtil, (int)_y); _y += 8;

                _g.DrawString("Efectivo:", _fReg, Brushes.Black, _x + 20, _y);
                Monto(Info.EfectivoVentas.ToString("C2"), _fReg, Info.EfectivoVentas < 0 ? Brushes.Red : Brushes.Black, _y);
                _y += 25;

                foreach (MetodoResumen m in Info.DesgloseMetodos)
                {
                    _g.DrawString(m.Nombre + ":", _fReg, Brushes.Black, _x + 20, _y);
                    Monto(m.Total.ToString("C2"), _fReg, m.Total < 0 ? Brushes.Red : Brushes.Black, _y);
                    _y += 25;
                }

                _y += 20;
                _p._seccionActual = 4;
                return true;
            }

            private bool TotalYFirma()
            {
                if (Cortar(70 + FirmaResponsable.Alto(_g, _fReg))) return false;   // el total y la firma van juntos

                _g.FillRectangle(Brushes.Black, _x, (int)_y, _anchoUtil, 40);
                _g.DrawString("TOTAL GENERAL RECAUDADO:", _fSub, Brushes.White, _x + 10, _y + 10);
                Monto(Info.TotalGeneralRecaudado.ToString("C2"), _fSub, Brushes.White, _y + 10);
                _y += 70;

                // Lo tiene que firmar un responsable: firma, aclaración y fecha.
                _y = FirmaResponsable.Dibujar(_g, _x, _y, _anchoUtil, _fReg);

                _p._seccionActual = 5;
                return true;
            }
        }
    }
}
