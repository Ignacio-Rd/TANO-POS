using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Data.SqlClient;
using System.Globalization;
using Dominio;
using Negocio_;
using Negocio_.Calculos;
using Negocios;

namespace Negocios
{
    public class ArticuloNegocio
    {
        // Lo que se muestra en lugar de la marca o el rubro cuando el artículo no tiene.
        public const string SinMarca = "(sin marca)";
        public const string SinRubro = "(sin rubro)";

        // Todas las lecturas de artículos con su marca y rubro salen de acá. Va con LEFT JOIN: con el JOIN de antes,
        // un artículo sin marca o sin rubro (cargado por fuera del programa o de una base vieja) no aparecía en
        // Artículos, la caja no lo encontraba al escanearlo y el alta dejaba repetir su código.
        // Si a una consulta se le agrega filtro, las columnas van con alias (A.Codigo, M.Descripcion...).
        private const string ConsultaArticulos =
            "SELECT A.Id, A.Codigo, A.Nombre, A.Descripcion, A.ImagenUrl, A.Precio, A.PrecioCosto, A.Stock, " +
            "A.IdMarca, M.Descripcion AS Marca, A.IdCategoria, C.Descripcion AS Tipo " +
            "FROM ARTICULOS A LEFT JOIN MARCAS M ON A.IdMarca = M.Id LEFT JOIN CATEGORIAS C ON A.IdCategoria = C.Id";

        // Una fila de ConsultaArticulos. Los NULL no rompen la lectura: texto vacío, precio 0,
        // y marca/rubro con Id 0 y "(sin marca)" / "(sin rubro)" (en Modificar obliga a elegir uno).
        private static Articulos LeerArticulo(SqlDataReader lector, bool redondearPrecios)
        {
            decimal precio = lector["Precio"] is DBNull ? 0m : Convert.ToDecimal(lector["Precio"]);
            decimal costo = lector["PrecioCosto"] is DBNull ? 0m : Convert.ToDecimal(lector["PrecioCosto"]);
            if (redondearPrecios)
            {
                precio = Math.Round(precio, 2, MidpointRounding.AwayFromZero);
                costo = Math.Round(costo, 2, MidpointRounding.AwayFromZero);
            }

            return new Articulos
            {
                Id = (int)lector["Id"],
                codigo = lector["Codigo"] as string ?? string.Empty,
                Nombre = lector["Nombre"] as string ?? string.Empty,
                Descripcion = lector["Descripcion"] as string ?? string.Empty,
                URL = lector["ImagenUrl"] as string,
                Precio = precio,
                PrecioCosto = costo,
                Stock = (int)lector["Stock"],
                Marca = lector["Marca"] is DBNull
                    ? new Marca { Id = 0, Descripcion = SinMarca }
                    : new Marca { Id = (int)lector["IdMarca"], Descripcion = (string)lector["Marca"] },
                Categoria = lector["Tipo"] is DBNull
                    ? new categoria { Id = 0, Descripcion = SinRubro }
                    : new categoria { Id = (int)lector["IdCategoria"], Descripcion = (string)lector["Tipo"] }
            };
        }

        // ConsultaArticulos + condición (con parámetros) + orden; devuelve todas las filas.
        private static List<Articulos> LeerArticulos(string condicion, string orden, bool redondearPrecios,
                                                     params KeyValuePair<string, object>[] parametros)
        {
            var lista = new List<Articulos>();
            AccesoDATOS datos = new AccesoDATOS();
            try
            {
                datos.SetearConsulta(ConsultaArticulos +
                                     (string.IsNullOrEmpty(condicion) ? "" : " WHERE " + condicion) +
                                     (string.IsNullOrEmpty(orden) ? "" : " ORDER BY " + orden));
                foreach (var p in parametros)
                    datos.setearParametro(p.Key, p.Value);
                datos.EjecutarLectura();

                while (datos.Lector.Read())
                    lista.Add(LeerArticulo(datos.Lector, redondearPrecios));
                return lista;
            }
            finally
            {
                datos.CerrarConexion();
            }
        }

        private static KeyValuePair<string, object> Parametro(string nombre, object valor)
        {
            return new KeyValuePair<string, object>(nombre, valor ?? DBNull.Value);
        }

        public List<Articulos> listar()
        {
            return LeerArticulos(null, "A.Nombre ASC", true);
        }

        // Un artículo con TODOS sus datos (marca y rubro con su id), listo para abrir en la pantalla de modificación.
        // Devuelve una copia nueva leída de la base: se puede editar sin tocar lo que ya hay cargado en otra pantalla.
        // Null si no existe.
        public Articulos ObtenerCompletoPorCodigo(string codigo)
        {
            if (string.IsNullOrWhiteSpace(codigo))
                return null;

            return LeerArticuloCompleto("A.Codigo = @valor", codigo.Trim());
        }

        public Articulos ObtenerCompletoPorId(int id)
        {
            return LeerArticuloCompleto("A.Id = @valor", id);
        }

        private Articulos LeerArticuloCompleto(string condicion, object valor)
        {
            return LeerArticulos(condicion, null, true, Parametro("@valor", valor)).FirstOrDefault();
        }

        public decimal ObtenerPrecioPorId(int id)
        {
            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                // 1. Corregir el parámetro y la consulta si 'id' es el código.
                // Si 'id' en el parámetro se refiere al campo 'codigo' de la tabla:
                datos.SetearConsulta("SELECT Precio FROM ARTICULOS WHERE Id = @ID");
                datos.setearParametro("@id", id);

                // 2. 🚨 USAR EjecutarScalar() 🚨
                // Ejecuta la consulta y devuelve el primer valor de la primera fila (el Precio).
                object resultado = datos.EjecutarScalar();

                if (resultado != null && resultado != DBNull.Value)
                {
                    // Convertir el resultado (que es un decimal de SQL) a decimal de C#
                    // Puedes usar Convert.ToDecimal o un casting seguro.
                    return Convert.ToDecimal(resultado);
                }

                // Si no encuentra el precio (el artículo no existe), devuelve 0.
                return 0;
            }
            catch (Exception ex)
            {
                // Manejo de la excepción
                throw new Exception("Error al obtener el precio del artículo.", ex);
            }
            finally
            {
                // Asegurarse de cerrar la conexión
                // Esto puede ser opcional si EjecutarScalar() ya cierra la conexión internamente.
                // datos.CerrarConexion(); 
            }
        }

        public decimal ObtenerPrecioVentaPorCodigo( string id)
        {
            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                // 1. Corregir el parámetro y la consulta si 'id' es el código.
                // Si 'id' en el parámetro se refiere al campo 'codigo' de la tabla:
                datos.SetearConsulta("SELECT Precio FROM ARTICULOS WHERE Codigo = @ID");
                datos.setearParametro("@id", id);

                // 2. 🚨 USAR EjecutarScalar() 🚨
                // Ejecuta la consulta y devuelve el primer valor de la primera fila (el Precio).
                object resultado = datos.EjecutarScalar();

                if (resultado != null && resultado != DBNull.Value)
                {
                    // Convertir el resultado (que es un decimal de SQL) a decimal de C#
                    // Puedes usar Convert.ToDecimal o un casting seguro.
                    return Convert.ToDecimal(resultado);
                }

                // Si no encuentra el precio (el artículo no existe), devuelve 0.
                return 0;
            }
            catch (Exception ex)
            {
                // Manejo de la excepción
                throw new Exception("Error al obtener el precio del artículo.", ex);
            }
            finally
            {
                // Asegurarse de cerrar la conexión
                // Esto puede ser opcional si EjecutarScalar() ya cierra la conexión internamente.
                // datos.CerrarConexion(); 
            }
        }

        public decimal ObtenerPrecioCostoPorId(string codigo)
        {
            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                // 1. Corregir el parámetro y la consulta si 'id' es el código.
                // Si 'id' en el parámetro se refiere al campo 'codigo' de la tabla:
                datos.SetearConsulta("SELECT PrecioCosto FROM ARTICULOS WHERE Codigo = @codigo");
                datos.setearParametro("@codigo", codigo);

                // 2. 🚨 USAR EjecutarScalar() 🚨
                // Ejecuta la consulta y devuelve el primer valor de la primera fila (el Precio).
                object resultado = datos.EjecutarScalar();

                if (resultado != null && resultado != DBNull.Value)
                {
                    // Convertir el resultado (que es un decimal de SQL) a decimal de C#
                    // Puedes usar Convert.ToDecimal o un casting seguro.
                    return Convert.ToDecimal(resultado);
                }

                // Si no encuentra el precio (el artículo no existe), devuelve 0.
                return 0;
            }
            catch (Exception ex)
            {
                // Manejo de la excepción
                throw new Exception("Error al obtener el precio del artículo.", ex);
            }
            finally
            {
                // Asegurarse de cerrar la conexión
                // Esto puede ser opcional si EjecutarScalar() ya cierra la conexión internamente.
                // datos.CerrarConexion(); 
            }
        }

        public string ObtenerNombrePorId(string codigo)
        {
            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                // 1. Corregir el parámetro y la consulta si 'id' es el código.
                // Si 'id' en el parámetro se refiere al campo 'codigo' de la tabla:
                datos.SetearConsulta("SELECT Nombre FROM ARTICULOS WHERE Codigo = @codigo");
                datos.setearParametro("@codigo", codigo);

                // 2. 🚨 USAR EjecutarScalar() 🚨
                // Ejecuta la consulta y devuelve el primer valor de la primera fila (el Precio).
                object resultado = datos.EjecutarScalar();

                if (resultado != null && resultado != DBNull.Value)
                {
                    // Convertir el resultado (que es un decimal de SQL) a decimal de C#
                    // Puedes usar Convert.ToDecimal o un casting seguro.
                    return Convert.ToString(resultado);
                }
                else
                {
                    return resultado != null ? resultado.ToString() : "No encontrado";
                }
                // Si no encuentra el precio (el artículo no existe), devuelve 0.
                
            }
            catch (Exception ex)
            {
                // Manejo de la excepción
                throw new Exception("Error al obtener el precio del artículo.", ex);
            }
            finally
            {
                datos.CerrarConexion(); 
            }
        }

        public void Agregar(Articulos nuevo)
        {

            AccesoDATOS datos = new AccesoDATOS();

            try
            {

                datos.SetearConsulta("insert into ARTICULOS (Codigo, Nombre, Descripcion, IdMarca, IdCategoria, Precio, Stock, PrecioCosto) values (@codigo, @nombre, @descripcion, @idMarca, @idCategoria, @Precio, @stock, @Preciocosto)");

                // Antes estos tres valores se pegaban en el SQL: un apóstrofe (D'Onofrio) lo rompía y permitía inyección.
                // El "?? ''" mantiene el comportamiento anterior: un valor nulo se guardaba como texto vacío.
                datos.setearParametro("@codigo", nuevo.codigo ?? "");
                datos.setearParametro("@nombre", nuevo.Nombre ?? "");
                datos.setearParametro("@descripcion", nuevo.Descripcion ?? "");

                datos.setearParametro("@idMarca", nuevo.Marca.Id);
                datos.setearParametro("@idCategoria", nuevo.Categoria.Id);
                datos.setearParametro("@Precio", ADosDecimales(nuevo.Precio));
                datos.setearParametro("@stock", nuevo.Stock);
                datos.setearParametro("Preciocosto", ADosDecimales(nuevo.PrecioCosto));

                datos.EjecutarAccion();
            }
            catch (Exception)
            {

                throw;
            }

            finally
            {
                datos.CerrarConexion();
            }


        }


        // TipoAjuste con que queda en el historial un cambio de precio hecho a mano sobre un solo artículo.
        public const string TipoAjusteModificacion = "MODIFICACION";

        public void Modificar(Articulos modificar)
        {
            AccesoDATOS datos = new AccesoDATOS();
            try
            {
                // Validación preventiva
                if (modificar.Marca == null || modificar.Categoria == null)
                    throw new Exception("La Marca o Categoría no son válidas.");

                // Todo en una transacción. Si cambia el precio de venta o el costo, el cambio también queda en el historial de
                // cambios de precios (el mismo que el de los aumentos por rubro / marca / producto), con lo de antes y lo de después:
                // así aparece en "Último cambio de precios" y se puede deshacer. Si el stock, el nombre, etc. cambian pero
                // los precios no, no se registra nada. (Si la base todavía no tiene las tablas del historial, solo se guarda el artículo.)
                datos.SetearConsulta(
                    "SET XACT_ABORT ON; BEGIN TRANSACTION; " +
                    "DECLARE @precioAntes decimal(18,2), @costoAntes decimal(18,2); " +
                    "SELECT @precioAntes = ISNULL(Precio, 0), @costoAntes = ISNULL(PrecioCosto, 0) FROM ARTICULOS WITH (UPDLOCK) WHERE Id = @id; " +
                    "UPDATE ARTICULOS SET Codigo = @codigo, Nombre = @nombre, Descripcion = @descripcion, IdMarca = @idmarca, IdCategoria = @idcategoria, Precio = @precio, Stock = @stock, PrecioCosto = @Preciocosto WHERE Id = @id; " +
                    "IF @@ROWCOUNT > 0 AND @precioAntes IS NOT NULL AND (@precioAntes <> @precio OR @costoAntes <> @Preciocosto) " +
                    "AND OBJECT_ID(N'dbo.AJUSTES_PRECIOS', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.AJUSTES_PRECIOS_DETALLE', N'U') IS NOT NULL " +
                    "BEGIN " +
                    "DECLARE @idAjuste int; " +
                    "INSERT INTO AJUSTES_PRECIOS (Usuario, Alcance, TipoAjuste, Valor, Excepciones) VALUES (@usuario, @alcance, '" + TipoAjusteModificacion + "', 0, NULL); " +
                    "SET @idAjuste = SCOPE_IDENTITY(); " +
                    "INSERT INTO AJUSTES_PRECIOS_DETALLE (IdAjuste, IdArticulo, Codigo, Nombre, CostoAntes, CostoDespues, PrecioAntes, PrecioDespues) " +
                    "VALUES (@idAjuste, @id, LEFT(@codigo, 50), LEFT(@nombre, 100), @costoAntes, @Preciocosto, @precioAntes, @precio); " +
                    "END; " +
                    "COMMIT TRANSACTION;");

                string alcance = "Producto: " + modificar.codigo + " - " + modificar.Nombre;
                datos.setearParametro("@usuario", Environment.UserName);
                datos.setearParametro("@alcance", alcance.Length > 200 ? alcance.Substring(0, 200) : alcance);
                datos.setearParametro("@codigo", modificar.codigo);
                datos.setearParametro("@nombre", modificar.Nombre);
                datos.setearParametro("@descripcion", modificar.Descripcion);
                datos.setearParametro("@idmarca", modificar.Marca.Id);
                datos.setearParametro("@idcategoria", modificar.Categoria.Id);
                datos.setearParametro("@precio", ADosDecimales(modificar.Precio));
                datos.setearParametro("@id", modificar.Id);
                datos.setearParametro("@stock", modificar.Stock);
                datos.setearParametro("@Preciocosto", ADosDecimales(modificar.PrecioCosto));

                datos.EjecutarAccion();
            }
            catch (Exception) { throw; }
        }

        // ---------- Edición rápida desde la grilla de Artículos ----------
        // Cambian UNA sola columna del artículo (filtrando por su Id). valorAnterior es lo que mostraba la grilla: si en la
        // base ya hay otra cosa (una venta descontó stock, otra pantalla cambió el precio) no se pisa nada y se devuelve
        // CambiadoEnOtraPantalla con el valor actual. Si el valor nuevo es igual al de antes, no se ejecuta ningún SQL.
        // Un error de SQL o de conexión sube tal cual (la transacción ya quedó deshecha) para que la pantalla avise.

        public ResultadoEdicionRapida ActualizarPrecioCosto(int idArticulo, decimal valorAnterior, decimal valorNuevo)
        {
            return ActualizarPrecio(CampoEdicionRapida.PrecioCosto, idArticulo, valorAnterior, valorNuevo);
        }

        public ResultadoEdicionRapida ActualizarPrecioVenta(int idArticulo, decimal valorAnterior, decimal valorNuevo)
        {
            return ActualizarPrecio(CampoEdicionRapida.PrecioVenta, idArticulo, valorAnterior, valorNuevo);
        }

        public ResultadoEdicionRapida ActualizarStock(int idArticulo, int valorAnterior, int valorNuevo)
        {
            ExigirId(idArticulo);
            string error = ReglasEdicionRapida.ErrorDeStock(valorNuevo);
            if (error != null)
                throw new ArgumentOutOfRangeException(nameof(valorNuevo), valorNuevo, error);

            if (valorNuevo == valorAnterior)
                return new ResultadoEdicionRapida(EstadoEdicionRapida.SinCambios, valorAnterior);

            // El stock no va al historial de cambios de precios (igual que en Modificar).
            const string sql =
                "SET NOCOUNT ON; SET XACT_ABORT ON; " +
                "DECLARE @estado int, @actual int; " +
                "BEGIN TRANSACTION; " +
                "SELECT @actual = Stock FROM ARTICULOS WITH (UPDLOCK, ROWLOCK) WHERE Id = @id; " +
                "IF @actual IS NULL SET @estado = 3; " +
                "ELSE IF @actual <> @anterior SET @estado = 2; " +
                "ELSE IF @actual = @nuevo SET @estado = 1; " +
                "ELSE " +
                "BEGIN " +
                "UPDATE ARTICULOS SET Stock = @nuevo WHERE Id = @id; " +
                "SET @actual = @nuevo; SET @estado = 0; " +
                "END; " +
                "COMMIT TRANSACTION; " +
                "SELECT @estado AS Estado, CAST(ISNULL(@actual, 0) AS decimal(19,4)) AS ValorActual;";

            AccesoDATOS datos = new AccesoDATOS();
            try
            {
                datos.SetearConsulta(sql);
                datos.setearParametro("@id", System.Data.SqlDbType.Int, idArticulo);
                datos.setearParametro("@anterior", System.Data.SqlDbType.Int, valorAnterior);
                datos.setearParametro("@nuevo", System.Data.SqlDbType.Int, valorNuevo);
                return LeerResultadoEdicion(datos);
            }
            finally
            {
                datos.CerrarConexion();
            }
        }

        private ResultadoEdicionRapida ActualizarPrecio(CampoEdicionRapida campo, int idArticulo, decimal valorAnterior, decimal valorNuevo)
        {
            ExigirId(idArticulo);
            valorNuevo = ReglasEdicionRapida.RedondearPrecio(valorNuevo);
            string error = ReglasEdicionRapida.ErrorDePrecio(valorNuevo);
            if (error != null)
                throw new ArgumentOutOfRangeException(nameof(valorNuevo), valorNuevo, error);

            // La base guarda money (hasta 4 decimales) y la grilla muestra 2: se compara siempre redondeado a 2.
            if (valorNuevo == ReglasEdicionRapida.RedondearPrecio(valorAnterior))
                return new ResultadoEdicionRapida(EstadoEdicionRapida.SinCambios, valorAnterior);

            // Nombre de columna elegido de una lista fija (nunca viene de lo que escribe el usuario).
            bool esCosto = campo == CampoEdicionRapida.PrecioCosto;
            string columna = esCosto ? "PrecioCosto" : "Precio";

            // Todo en una transacción. Igual que Modificar: el cambio de precio queda en el historial de cambios de precios
            // (TipoAjuste MODIFICACION, con lo de antes y lo de después), así aparece en "Último cambio de precios" y se
            // puede deshacer. Si la base todavía no tiene las tablas del historial, solo se guarda el artículo.
            string sql =
                "SET NOCOUNT ON; SET XACT_ABORT ON; " +
                "DECLARE @estado int, @actual decimal(19,4), @precioAntes decimal(18,2), @costoAntes decimal(18,2), " +
                "@codigo varchar(50), @nombre varchar(100), @idAjuste int; " +
                "BEGIN TRANSACTION; " +
                "SELECT @actual = ISNULL(" + columna + ", 0), @precioAntes = ISNULL(Precio, 0), @costoAntes = ISNULL(PrecioCosto, 0), " +
                "@codigo = Codigo, @nombre = Nombre " +
                "FROM ARTICULOS WITH (UPDLOCK, ROWLOCK) WHERE Id = @id; " +
                "IF @actual IS NULL SET @estado = 3; " +
                "ELSE IF ROUND(@actual, 2) <> ROUND(@anterior, 2) SET @estado = 2; " +
                "ELSE IF ROUND(@actual, 2) = @nuevo SET @estado = 1; " +
                "ELSE " +
                "BEGIN " +
                "UPDATE ARTICULOS SET " + columna + " = @nuevo WHERE Id = @id; " +
                "IF OBJECT_ID(N'dbo.AJUSTES_PRECIOS', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.AJUSTES_PRECIOS_DETALLE', N'U') IS NOT NULL " +
                "BEGIN " +
                "INSERT INTO AJUSTES_PRECIOS (Usuario, Alcance, TipoAjuste, Valor, Excepciones) " +
                "VALUES (@usuario, LEFT(N'Producto: ' + ISNULL(@codigo, '') + N' - ' + ISNULL(@nombre, ''), 200), @tipoAjuste, 0, NULL); " +
                "SET @idAjuste = SCOPE_IDENTITY(); " +
                "INSERT INTO AJUSTES_PRECIOS_DETALLE (IdAjuste, IdArticulo, Codigo, Nombre, CostoAntes, CostoDespues, PrecioAntes, PrecioDespues) " +
                "VALUES (@idAjuste, @id, @codigo, @nombre, @costoAntes, " +
                (esCosto ? "@nuevo" : "@costoAntes") + ", @precioAntes, " + (esCosto ? "@precioAntes" : "@nuevo") + "); " +
                "END; " +
                "SET @actual = @nuevo; SET @estado = 0; " +
                "END; " +
                "COMMIT TRANSACTION; " +
                "SELECT @estado AS Estado, ISNULL(@actual, 0) AS ValorActual;";

            AccesoDATOS datos = new AccesoDATOS();
            try
            {
                datos.SetearConsulta(sql);
                datos.setearParametro("@id", System.Data.SqlDbType.Int, idArticulo);
                ParametroImporte(datos, "@anterior", valorAnterior);
                ParametroImporte(datos, "@nuevo", valorNuevo);
                datos.setearParametro("@usuario", System.Data.SqlDbType.NVarChar, Environment.UserName).Size = 100;
                datos.setearParametro("@tipoAjuste", System.Data.SqlDbType.VarChar, TipoAjusteModificacion).Size = 20;
                return LeerResultadoEdicion(datos);
            }
            finally
            {
                datos.CerrarConexion();
            }
        }

        // decimal(19,4): alcanza para todo lo que guarda una columna money sin perder decimales.
        private static void ParametroImporte(AccesoDATOS datos, string nombre, decimal valor)
        {
            SqlParameter parametro = datos.setearParametro(nombre, System.Data.SqlDbType.Decimal, valor);
            parametro.Precision = 19;
            parametro.Scale = 4;
        }

        private static ResultadoEdicionRapida LeerResultadoEdicion(AccesoDATOS datos)
        {
            datos.EjecutarLectura();
            if (!datos.Lector.Read())
                throw new InvalidOperationException("La base no devolvió el resultado de la actualización.");

            int estado = Convert.ToInt32(datos.Lector["Estado"]);
            decimal actual = Convert.ToDecimal(datos.Lector["ValorActual"]);

            switch (estado)
            {
                case 0: return new ResultadoEdicionRapida(EstadoEdicionRapida.Guardado, actual);
                case 1: return new ResultadoEdicionRapida(EstadoEdicionRapida.SinCambios, actual);
                case 2: return new ResultadoEdicionRapida(EstadoEdicionRapida.CambiadoEnOtraPantalla, actual);
                case 3: return new ResultadoEdicionRapida(EstadoEdicionRapida.NoExiste, 0m);
                default: throw new InvalidOperationException("Resultado desconocido de la actualización: " + estado);
            }
        }

        private static void ExigirId(int idArticulo)
        {
            if (idArticulo <= 0)
                throw new ArgumentOutOfRangeException(nameof(idArticulo), idArticulo, "El artículo no tiene un Id válido.");
        }

        // Los precios se guardan siempre con 2 decimales (la columna es money y admitía 4).
        private static decimal ADosDecimales(decimal valor)
        {
            return Math.Round(valor, 2, MidpointRounding.AwayFromZero);
        }



        // "%", "_" y "[" tienen significado especial dentro de un LIKE: se escapan para que se busquen como texto común.
        private static string EscaparLike(string texto)
        {
            if (string.IsNullOrEmpty(texto))
                return "";

            return texto.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
        }

        // Acepta "100.5" (como antes) y también "100,5". Cualquier otra cosa se rechaza antes de tocar la base.
        private static decimal ParsearPrecio(string texto)
        {
            decimal precio;
            const NumberStyles estilo = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

            if (decimal.TryParse(texto, estilo, CultureInfo.InvariantCulture, out precio) ||
                decimal.TryParse(texto, estilo, CultureInfo.CurrentCulture, out precio))
                return precio;

            throw new ArgumentException("El precio a filtrar no es un número válido: '" + texto + "'.", nameof(texto));
        }

        public List<Articulos> filtrar(string campo, string criterio, string filtro)
        {

            //"Código","Precio","Nombre","Marca","Cateogoria")

            // El texto que escribe el usuario NUNCA se pega en el SQL: viaja como parámetro (@filtro).
            if (campo == "Precio ")
            {
                string operador = criterio == "Mayor a" ? ">" : criterio == "Menor a" ? "<" : "=";
                return LeerArticulos("A.Precio " + operador + " @filtro", null, false, Parametro("@filtro", ParsearPrecio(filtro)));
            }

            string columna = campo == "Código" ? "A.Codigo"
                           : campo == "Nombre" ? "A.Nombre"
                           : campo == "Marca" ? "M.Descripcion"
                           : "C.Descripcion";

            string texto = EscaparLike(filtro);
            string patron = criterio == "Comienza con" ? texto + "%"
                          : criterio == "Termina con" ? "%" + texto
                          : "%" + texto + "%";

            return LeerArticulos(columna + " like @filtro", null, false, Parametro("@filtro", patron));
        }

        public void Eliminar(int Id)
        {
            try
            {

                AccesoDATOS datos = new AccesoDATOS();
                datos.SetearConsulta("DELETE FROM ARTICULOS WHERE Id = @id");
                datos.setearParametro("@id", Id);

                datos.EjecutarAccion();

            }
            catch (Exception)
            {
                throw;
            }


        }

        public List<Articulos> Obtener_Por_Codigo(string codigo, bool esVenta)
        {
            // La caja, el ingreso de mercadería y el cambio de precios buscan por acá: un artículo sin marca o sin rubro
            // también se encuentra (antes la caja lo daba por inexistente).
            return LeerArticulos("A.Codigo = @codigo", null, false, Parametro("@codigo", codigo));
        }

        // Devuelve false si no había stock suficiente (en ese caso no se descuenta nada y queda registrado en log_errores.txt).
        public bool Descontar_Stock(string producto, int cantidad)
        {
            AccesoDATOS datos = new AccesoDATOS();
            try
            {
                // Restamos la cantidad exacta que se lleva el cliente
                datos.SetearConsulta("UPDATE ARTICULOS SET Stock = Stock - @cantidad WHERE Codigo = @codigo AND Stock >= @cantidad");
                datos.setearParametro("@codigo", producto);
                datos.setearParametro("@cantidad", cantidad);
                bool descontado = datos.EjecutarAccion() > 0;

                if (!descontado)
                    RegistroErrores.Registrar("Stock insuficiente: se intentó descontar " + cantidad + " unidad(es) del código '" + producto + "' y no se descontó nada.", "Descuento de stock");

                return descontado;
            }
            catch (Exception) { throw; }
            finally { datos.CerrarConexion(); }
        }

        public void Reponer_Stock(string producto)
        {
            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                // Suma 1 al stock del producto cuyo código coincide
                datos.SetearConsulta("UPDATE ARTICULOS SET Stock = Stock + 1 WHERE Codigo = @codigo");
                datos.setearParametro("@codigo", producto);
                datos.EjecutarAccion();
            }
            catch (Exception)
            {
                throw;
            }
            finally
            {
                datos.CerrarConexion();
            }
        }

        public bool Obtener_Por_Codigo_Altas(string codigo) {
            // ¿Ya existe un artículo con ese código? Cuenta también los que no tienen marca o rubro:
            // antes esos no se veían y el alta dejaba cargar el mismo código dos veces.
            return LeerArticulos("A.Codigo = @codigo", null, false, Parametro("@codigo", codigo.Trim())).Count > 0;
        }

        public List<Articulos> buscarmarca(string Marca)
        {
            return LeerArticulos("M.Descripcion = @marca", "A.Nombre ASC", false, Parametro("@marca", Marca));
        }

        // Trae también los artículos del rubro que no tienen marca.
        public List<Articulos> buscarrubro(string cateogoria)
        {
            return LeerArticulos("C.Descripcion = @categoria", "A.Nombre ASC", false, Parametro("@categoria", cateogoria));
        }

        public void AumentarPorCodigo(string codigo, decimal porcentajeOCifra, string tipoAjuste)
        {
            string query = "";

            try
            {
                AccesoDATOS datos = new AccesoDATOS();

                // La lógica de actualización de precios es la misma
                query = AjusteDePrecios.SentenciaUpdate(tipoAjuste);

                // El cambio clave: filtramos por la columna Codigo
                query += " WHERE Codigo = @codigo";

                datos.SetearConsulta(query);
                datos.setearParametro("@codigo", codigo);
                datos.setearParametro("@val", porcentajeOCifra);

                datos.EjecutarAccion();
            }
            catch (Exception)
            {
                throw;
            }
        }




    }


}

    

