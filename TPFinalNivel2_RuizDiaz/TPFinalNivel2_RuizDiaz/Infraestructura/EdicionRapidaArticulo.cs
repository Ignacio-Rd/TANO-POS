using System.Globalization;
using Dominio;
using Negocios;

namespace TPFinalNivel2_RuizDiaz.Infraestructura
{
    // Qué se escribió en una celda editable de la grilla de Artículos y si se puede guardar.
    public sealed class ValidacionCeldaArticulo
    {
        private ValidacionCeldaArticulo(bool esValida, bool hayCambio, decimal valor, string mensaje)
        {
            EsValida = esValida;
            HayCambio = hayCambio;
            Valor = valor;
            Mensaje = mensaje;
        }

        public bool EsValida { get; private set; }

        // Válida y distinta del valor que tenía: solo en ese caso se escribe en la base.
        public bool HayCambio { get; private set; }

        // El valor ya interpretado (precio redondeado a 2 decimales; stock entero).
        public decimal Valor { get; private set; }

        // Motivo para mostrar cuando no es válida.
        public string Mensaje { get; private set; }

        internal static ValidacionCeldaArticulo Invalida(string mensaje)
        {
            return new ValidacionCeldaArticulo(false, false, 0m, mensaje);
        }

        internal static ValidacionCeldaArticulo Valida(decimal valor, bool hayCambio)
        {
            return new ValidacionCeldaArticulo(true, hayCambio, valor, null);
        }
    }

    // Qué hace la tecla Enter en la grilla de Artículos.
    public enum AccionEnter
    {
        // Dejar que la grilla haga lo de siempre (en columnas de solo lectura: bajar a la fila siguiente).
        Normal,
        // Primer Enter sobre Precio Costo / Precio Venta / Stock: entrar a editar con el texto seleccionado.
        EmpezarEdicion,
        // Segundo Enter: confirmar y guardar, quedándose en la misma celda.
        ConfirmarEdicion,
        // Enter que se repite por dejar la tecla apretada justo después de guardar: no vuelve a abrir la edición.
        Ignorar
    }

    // Edición directa de Precio Costo, Precio Venta y Stock en la grilla de Artículos: qué columnas se pueden editar,
    // cómo se lee lo que escribe el usuario y cómo se lee / cambia ese dato en el artículo. Sin controles: se prueba solo.
    public static class EdicionRapidaArticulo
    {
        // Las columnas de la grilla se generan desde las propiedades de Articulos (DataPropertyName = nombre de la propiedad).
        public static bool TryCampoDeColumna(string propiedad, out CampoEdicionRapida campo)
        {
            switch (propiedad)
            {
                case nameof(Articulos.PrecioCosto): campo = CampoEdicionRapida.PrecioCosto; return true;
                case nameof(Articulos.Precio): campo = CampoEdicionRapida.PrecioVenta; return true;
                case nameof(Articulos.Stock): campo = CampoEdicionRapida.Stock; return true;
                default: campo = default(CampoEdicionRapida); return false;
            }
        }

        // Doble Enter: el primero entra a editar, el segundo guarda. esRepeticion = la tecla quedó apretada (autorepetición).
        public static AccionEnter DecidirEnter(bool enEdicion, bool celdaEditable, bool esRepeticion)
        {
            if (!enEdicion && !celdaEditable)
                return AccionEnter.Normal;
            // Con la tecla apretada no se encadena "abrir -> guardar -> abrir...": solo cuenta cada pulsación nueva.
            if (esRepeticion)
                return AccionEnter.Ignorar;
            return enEdicion ? AccionEnter.ConfirmarEdicion : AccionEnter.EmpezarEdicion;
        }

        public static decimal ValorDe(Articulos articulo, CampoEdicionRapida campo)
        {
            switch (campo)
            {
                case CampoEdicionRapida.PrecioCosto: return articulo.PrecioCosto;
                case CampoEdicionRapida.PrecioVenta: return articulo.Precio;
                default: return articulo.Stock;
            }
        }

        public static void Asignar(Articulos articulo, CampoEdicionRapida campo, decimal valor)
        {
            switch (campo)
            {
                case CampoEdicionRapida.PrecioCosto: articulo.PrecioCosto = valor; break;
                case CampoEdicionRapida.PrecioVenta: articulo.Precio = valor; break;
                default: articulo.Stock = (int)valor; break;
            }
        }

        // texto: lo que quedó escrito en la celda ("3.900,00", "3900.5", "16"...). Acepta punto o coma decimal,
        // con o sin separador de miles, sin depender de la configuración regional de Windows.
        public static ValidacionCeldaArticulo Validar(CampoEdicionRapida campo, string texto, decimal valorOriginal)
        {
            string escrito = (texto ?? "").Trim();

            if (campo == CampoEdicionRapida.Stock)
            {
                int stock;
                if (!LectorNumerico.TryEntero(escrito, out stock))
                    return ValidacionCeldaArticulo.Invalida(
                        "El stock tiene que ser un número entero de 0 en adelante, sin decimales ni signos" + Escrito(escrito) + ".");

                string errorStock = ReglasEdicionRapida.ErrorDeStock(stock);
                if (errorStock != null)
                    return ValidacionCeldaArticulo.Invalida(errorStock);

                return ValidacionCeldaArticulo.Valida(stock, stock != valorOriginal);
            }

            decimal precio;
            if (!LectorNumerico.TryDecimal(escrito, out precio))
                return ValidacionCeldaArticulo.Invalida(
                    "El " + ReglasEdicionRapida.Nombre(campo) + " tiene que ser un número de 0 en adelante (por ejemplo 1500 o 1500,50)" + Escrito(escrito) + ".");

            precio = ReglasEdicionRapida.RedondearPrecio(precio);
            string errorPrecio = ReglasEdicionRapida.ErrorDePrecio(precio);
            if (errorPrecio != null)
                return ValidacionCeldaArticulo.Invalida(errorPrecio);

            return ValidacionCeldaArticulo.Valida(precio, precio != ReglasEdicionRapida.RedondearPrecio(valorOriginal));
        }

        // Cómo se muestra el valor en los avisos (igual que la grilla: precios con 2 decimales).
        public static string Mostrar(CampoEdicionRapida campo, decimal valor)
        {
            return campo == CampoEdicionRapida.Stock
                ? ((int)valor).ToString(CultureInfo.CurrentCulture)
                : valor.ToString("N2", CultureInfo.CurrentCulture);
        }

        private static string Escrito(string escrito)
        {
            if (escrito.Length == 0)
                return " (quedó vacío)";
            return " (se escribió \"" + (escrito.Length > 30 ? escrito.Substring(0, 30) + "…" : escrito) + "\")";
        }
    }
}
