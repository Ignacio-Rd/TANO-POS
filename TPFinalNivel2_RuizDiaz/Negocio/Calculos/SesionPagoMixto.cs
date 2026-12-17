using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Dominio;

namespace Negocio_.Calculos
{
    // El estado de la carga de un pago mixto en "Cobrar venta", sin pantalla ni base de datos (así se prueba sola).
    //
    // Cómo se usa: hay un medio "elegido" (← →, o escribiendo su nombre) y un monto. Agregar() suma una línea con ese medio y
    // ese monto (porción del subtotal de productos); el saldo restante baja. Cuando el saldo llega a cero se puede finalizar.
    // El recargo de cada medio se calcula solo sobre su porción (ver CalculadoraPagos).
    public class SesionPagoMixto
    {
        private readonly List<Metodo_de_pago> _medios;
        private readonly List<PagoSolicitado> _lineas = new List<PagoSolicitado>();
        private int _indice;

        public SesionPagoMixto(decimal subtotal, IEnumerable<Metodo_de_pago> medios, string medioInicial = null)
        {
            if (medios == null)
                throw new ArgumentNullException(nameof(medios));

            _medios = medios.Where(m => m != null).ToList();
            if (_medios.Count == 0)
                throw new ArgumentException("No hay métodos de pago para elegir.", nameof(medios));

            Subtotal = CalculadoraPagos.Redondear(subtotal);
            if (Subtotal <= 0m)
                throw new ArgumentException("No hay un importe para repartir entre medios de pago.", nameof(subtotal));

            int inicial = string.IsNullOrEmpty(medioInicial)
                ? -1
                : _medios.FindIndex(m => string.Equals(m.MetodoPago, medioInicial, StringComparison.OrdinalIgnoreCase));
            _indice = inicial >= 0 ? inicial : 0;
        }

        // Suma de los productos, sin recargos.
        public decimal Subtotal { get; private set; }

        public IReadOnlyList<Metodo_de_pago> Medios { get { return _medios; } }

        public Metodo_de_pago MedioActual { get { return _medios[_indice]; } }

        // Las líneas cargadas, una por medio (si el mismo medio se carga dos veces, se suman antes de calcular el recargo).
        public IReadOnlyList<PagoVenta> Lineas { get { return CalculadoraPagos.Partes(_lineas); } }

        public int CantidadDeLineas { get { return Lineas.Count; } }

        // Lo que falta asignar del subtotal (cero cuando ya está todo repartido).
        public decimal Saldo
        {
            get { return CalculadoraPagos.SaldoRestante(Subtotal, _lineas.Select(l => l.MontoBase)); }
        }

        // Lo que se cobra con lo cargado hasta ahora (con el recargo de cada medio).
        public decimal TotalCobrado { get { return Lineas.Sum(l => l.Total); } }

        public decimal RecargoTotal { get { return Lineas.Sum(l => l.Recargo); } }

        // Se puede finalizar: hay al menos una línea y el saldo es cero.
        public bool Completa { get { return _lineas.Count > 0 && Saldo == 0m; } }

        // ---------- Elegir el medio ----------

        // Mueve el medio elegido sin dar la vuelta (igual que ← → en la registradora). Devuelve si cambió.
        public bool MoverMedio(int pasos)
        {
            int nuevo = Math.Max(0, Math.Min(_medios.Count - 1, _indice + pasos));
            bool cambio = nuevo != _indice;
            _indice = nuevo;
            return cambio;
        }

        // Elige el primer medio cuyo nombre empieza con lo escrito (sin importar mayúsculas ni tildes: "cre" -> Crédito).
        public bool ElegirPorTexto(string texto)
        {
            string buscado = Normalizar(texto);
            if (buscado.Length == 0)
                return false;

            int encontrado = _medios.FindIndex(m => Normalizar(m.MetodoPago).StartsWith(buscado, StringComparison.Ordinal));
            if (encontrado < 0)
                return false;

            _indice = encontrado;
            return true;
        }

        private static string Normalizar(string texto)
        {
            string descompuesto = (texto ?? string.Empty).Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(descompuesto.Length);
            foreach (char c in descompuesto)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sb.Append(c);
            }
            return sb.ToString();
        }

        // ---------- Cargar líneas ----------

        // Cómo quedaría una línea con el medio elegido y este monto (para mostrar el recargo antes de confirmarla).
        public PagoVenta Previsualizar(decimal montoBase)
        {
            decimal monto = CalculadoraPagos.Redondear(montoBase);
            Metodo_de_pago medio = MedioActual;
            decimal recargo = CalculadoraPagos.Recargo(monto, medio.porcentaje);

            return new PagoVenta
            {
                IdMetodo = medio.id,
                Metodo = medio.MetodoPago,
                MontoBase = monto,
                Porcentaje = medio.porcentaje,
                Recargo = recargo,
                Total = monto + recargo
            };
        }

        // Suma una línea con el medio elegido. Devuelve null si se pudo, o el mensaje de por qué no.
        public string Agregar(decimal montoBase)
        {
            decimal monto = CalculadoraPagos.Redondear(montoBase);

            if (monto <= 0m)
                return "Escribí un monto mayor a cero.";

            decimal saldo = Saldo;
            if (saldo <= 0m)
                return "Ya está todo repartido: Enter para finalizar.";
            if (monto > saldo)
                return "El monto supera el saldo restante (" + saldo.ToString("N2") + ").";

            Metodo_de_pago medio = MedioActual;
            _lineas.Add(new PagoSolicitado { IdMetodo = medio.id, Metodo = medio.MetodoPago, Porcentaje = medio.porcentaje, MontoBase = monto });

            // Con saldo pendiente, el medio elegido pasa al próximo todavía no usado: lo normal es completar con otro medio.
            if (Saldo > 0m)
                PasarAlProximoSinUsar();

            return null;
        }

        // Quita la última línea cargada. Devuelve false si no había ninguna.
        public bool QuitarUltima()
        {
            if (_lineas.Count == 0)
                return false;

            PagoSolicitado quitada = _lineas[_lineas.Count - 1];
            _lineas.RemoveAt(_lineas.Count - 1);

            // El medio de la línea quitada vuelve a quedar elegido: es el que seguramente se quiere corregir.
            int indice = _medios.FindIndex(m => m.id == quitada.IdMetodo);
            if (indice >= 0)
                _indice = indice;

            return true;
        }

        private void PasarAlProximoSinUsar()
        {
            for (int paso = 1; paso <= _medios.Count; paso++)
            {
                int candidato = (_indice + paso) % _medios.Count;
                if (!_lineas.Any(l => l.IdMetodo == _medios[candidato].id))
                {
                    _indice = candidato;
                    return;
                }
            }
        }

        // Lo que se manda a guardar: una entrada por línea cargada (el guardado vuelve a leer el recargo de la base).
        public List<PagoSolicitado> ParaGuardar()
        {
            return _lineas.Select(l => new PagoSolicitado
            {
                IdMetodo = l.IdMetodo,
                Metodo = l.Metodo,
                Porcentaje = l.Porcentaje,
                MontoBase = l.MontoBase
            }).ToList();
        }
    }
}
