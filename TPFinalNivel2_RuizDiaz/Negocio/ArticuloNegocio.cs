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

        public List<Articulos> listar()
        {
            List<Articulos> lista = new List<Articulos>();
            SqlConnection conexion = new SqlConnection();
            SqlCommand comando = new SqlCommand();
            SqlDataReader lector;


            try
            {
                conexion.ConnectionString = ConexionConfig.Cadena;
                comando.CommandType = System.Data.CommandType.Text;
                comando.CommandText = "select Codigo, Nombre, A.Descripcion Descripcion, ImagenUrl, Precio, PrecioCosto, " +
                    "C.Descripcion Tipo, M.Descripcion Marca, A.IdMarca, A.IdCategoria, A.Id IdArticulo, Stock from ARTICULOS A, CATEGORIAS C, MARCAS M where IdMarca = M.Id and IdCategoria = C.Id ORDER BY A.Nombre ASC";
                comando.Connection = conexion;

                conexion.Open();
                lector = comando.ExecuteReader();

                while (lector.Read())
                {


                    Articulos aux = new Articulos();
                    aux.Id = (int)lector["IdArticulo"];
                    aux.codigo = (string)lector["Codigo"];
                    aux.Nombre = (string)lector["Nombre"];
                    aux.Descripcion = (string)lector["Descripcion"];


                    if (!(lector["ImagenUrl"] is DBNull))
                    {
                        aux.URL = (string)lector["ImagenUrl"];
                    }

                    aux.Precio = Math.Round(lector.GetDecimal(4), 2, MidpointRounding.AwayFromZero);
                    aux.PrecioCosto = Math.Round(lector.GetDecimal(5), 2, MidpointRounding.AwayFromZero);
                    aux.Categoria = new categoria();
                    aux.Categoria.Descripcion = (string)lector["Tipo"];
                    aux.Categoria.Id = (int)lector["IdCategoria"];
                    aux.Marca = new Marca();
                    aux.Marca.Descripcion = (string)lector["Marca"];
                    aux.Marca.Id = (int)lector["IdMarca"];
                    aux.Stock = (int)lector["Stock"];


                    lista.Add(aux);


                }

                conexion.Close();

                return lista;




            }
            catch (Exception)
            {

                throw;
            }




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
            AccesoDATOS datos = new AccesoDATOS();
            try
            {
                datos.SetearConsulta(
                    "SELECT A.Id, A.Codigo, A.Nombre, A.Descripcion, A.ImagenUrl, A.Precio, A.PrecioCosto, A.Stock, " +
                    "A.IdMarca, M.Descripcion AS Marca, A.IdCategoria, C.Descripcion AS Tipo " +
                    "FROM ARTICULOS A INNER JOIN MARCAS M ON A.IdMarca = M.Id INNER JOIN CATEGORIAS C ON A.IdCategoria = C.Id " +
                    "WHERE " + condicion);
                datos.setearParametro("@valor", valor);
                datos.EjecutarLectura();

                if (!datos.Lector.Read())
                    return null;

                Articulos articulo = new Articulos();
                articulo.Id = (int)datos.Lector["Id"];
                articulo.codigo = (string)datos.Lector["Codigo"];
                articulo.Nombre = (string)datos.Lector["Nombre"];
                articulo.Descripcion = datos.Lector["Descripcion"] as string ?? string.Empty;
                if (!(datos.Lector["ImagenUrl"] is DBNull))
                    articulo.URL = (string)datos.Lector["ImagenUrl"];
                articulo.Precio = Math.Round(Convert.ToDecimal(datos.Lector["Precio"]), 2, MidpointRounding.AwayFromZero);
                articulo.PrecioCosto = Math.Round(Convert.ToDecimal(datos.Lector["PrecioCosto"]), 2, MidpointRounding.AwayFromZero);
                articulo.Stock = (int)datos.Lector["Stock"];
                articulo.Marca = new Marca { Id = (int)datos.Lector["IdMarca"], Descripcion = (string)datos.Lector["Marca"] };
                articulo.Categoria = new categoria { Id = (int)datos.Lector["IdCategoria"], Descripcion = (string)datos.Lector["Tipo"] };
                return articulo;
            }
            finally
            {
                datos.CerrarConexion();
            }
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

            List<Articulos> lista = new List<Articulos>();
            AccesoDATOS datos = new AccesoDATOS();
            try
            {
                string consulta = "select Codigo, Nombre, A.Descripcion Descripcion, ImagenUrl, " +
                    "Precio, PrecioCosto, C.Descripcion Tipo, M.Descripcion Marca, A.IdMarca, A.IdCategoria, A.Id, Stock from ARTICULOS A, CATEGORIAS C, MARCAS M where IdMarca = M.Id and IdCategoria = C.Id and ";

                // El texto que escribe el usuario NUNCA se pega en el SQL: viaja como parámetro (@filtro).
                if (campo == "Precio ")
                {
                    string operador = criterio == "Mayor a" ? ">" : criterio == "Menor a" ? "<" : "=";

                    consulta += " Precio " + operador + " @filtro";
                    datos.setearParametro("@filtro", ParsearPrecio(filtro));
                }
                else
                {
                    string columna = campo == "Código" ? "Codigo"
                                   : campo == "Nombre" ? "Nombre"
                                   : campo == "Marca" ? "M.Descripcion"
                                   : "C.Descripcion";

                    string texto = EscaparLike(filtro);
                    string patron = criterio == "Comienza con" ? texto + "%"
                                  : criterio == "Termina con" ? "%" + texto
                                  : "%" + texto + "%";

                    consulta += columna + " like @filtro";
                    datos.setearParametro("@filtro", patron);
                }

                datos.SetearConsulta(consulta);
                datos.EjecutarLectura();

                while (datos.Lector.Read())
                {


                    Articulos aux = new Articulos();
                    aux.Id = (int)datos.Lector["Id"];
                    aux.codigo = (string)datos.Lector["Codigo"];
                    aux.Nombre = (string)datos.Lector["Nombre"];
                    aux.Descripcion = (string)datos.Lector["Descripcion"];


                    if (!(datos.Lector["ImagenUrl"] is DBNull))
                    {
                        aux.URL = (string)datos.Lector["ImagenUrl"];
                    }

                    aux.Precio = datos.Lector.GetDecimal(4);
                    aux.PrecioCosto = datos.Lector.GetDecimal(5);
                    aux.Categoria = new categoria();
                    aux.Categoria.Descripcion = (string)datos.Lector["Tipo"];
                    aux.Categoria.Id = (int)datos.Lector["IdCategoria"];
                    aux.Marca = new Marca();
                    aux.Marca.Descripcion = (string)datos.Lector["Marca"];
                    aux.Marca.Id = (int)datos.Lector["IdMarca"];
                    aux.Stock = (int)datos.Lector["Stock"];


                    lista.Add(aux);


                }


                return lista;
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
            List<Articulos> lista = new List<Articulos>();
            AccesoDATOS datos = new AccesoDATOS();
            Articulos articulos = new Articulos();

            try
            {



                datos.SetearConsulta("select Codigo, Nombre, A.Descripcion Descripcion, ImagenUrl, Precio, PrecioCosto, C.Descripcion Tipo, M.Descripcion Marca, A.IdMarca, A.IdCategoria, A.Id, Stock from ARTICULOS A, CATEGORIAS C, MARCAS M where IdMarca = M.Id and IdCategoria = C.Id and A.Codigo = @codigo");
                datos.setearParametro("@codigo", codigo);

                datos.EjecutarLectura();

                while (datos.Lector.Read())
                {


                    Articulos aux = new Articulos();
                    aux.Id = (int)datos.Lector["Id"];
                    aux.codigo = (string)datos.Lector["Codigo"];
                    aux.Nombre = (string)datos.Lector["Nombre"];
                    aux.Descripcion = (string)datos.Lector["Descripcion"];
                    aux.Marca = new Marca();
                    aux.Marca.Descripcion = (string)datos.Lector["Marca"];




                    if (!(datos.Lector["ImagenUrl"] is DBNull))
                    {
                        aux.URL = (string)datos.Lector["ImagenUrl"];
                    }
                    aux.Precio = (decimal)datos.Lector["Precio"];
                    aux.PrecioCosto = (decimal)datos.Lector["PrecioCosto"];
                    aux.Stock = (int)datos.Lector["Stock"];


                    lista.Add(aux);


                }

                return lista;

            }

            catch (Exception)
            {

                throw;
            }

            finally { datos.CerrarConexion(); }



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
            try
            {
                List<Articulos> lista = new List<Articulos>();
                AccesoDATOS datos = new AccesoDATOS();
                Articulos articulos = new Articulos();


                datos.SetearConsulta("select Codigo, Nombre, A.Descripcion Descripcion, ImagenUrl, Precio, PrecioCosto, C.Descripcion Tipo, M.Descripcion Marca, A.IdMarca, A.IdCategoria, A.Id, Stock from ARTICULOS A, CATEGORIAS C, MARCAS M where IdMarca = M.Id and IdCategoria = C.Id and A.Codigo = @codigo");
                datos.setearParametro("@codigo", codigo.Trim());
                datos.EjecutarLectura();

                while (datos.Lector.Read())
                {


                    Articulos aux = new Articulos();
                    aux.codigo = (string)datos.Lector["Codigo"];
                    aux.Nombre = (string)datos.Lector["Nombre"];
                    aux.Descripcion = (string)datos.Lector["Descripcion"];
                    aux.Marca = new Marca();
                    aux.Marca.Descripcion = (string)datos.Lector["Marca"];




                    if (!(datos.Lector["ImagenUrl"] is DBNull))
                    {
                        aux.URL = (string)datos.Lector["ImagenUrl"];
                    }

                    aux.Precio = (decimal)datos.Lector["Precio"];
                    aux.PrecioCosto = (decimal)datos.Lector["PrecioCosto"];
                    aux.Stock = (int)datos.Lector["Stock"];


                    lista.Add(aux);


                }



                if (lista.Count == 0)
                {
                    return false;
                }
                else
                {
                    return true;
                }

            }

            catch (Exception)
            {

                throw;
            }

        }

        public List<Articulos> buscarmarca(string Marca)
        {
            List<Articulos> lista = new List<Articulos>();
            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                // 1. Agregamos los filtros de relación (A.IdCategoria = C.Id y A.IdMarca = M.Id)
                // 2. Dejamos A.Id sin alias para que coincida con tu mapeo abajo
                string consulta = "select Codigo, Nombre, A.Descripcion Descripcion, Precio, PrecioCosto, C.Descripcion Tipo, M.Descripcion Marca, A.Id, Stock " +
                                  "from ARTICULOS A, CATEGORIAS C, MARCAS M " +
                                  "where A.IdCategoria = C.Id AND A.IdMarca = M.Id AND M.Descripcion = @marca ORDER BY Nombre ASC";

                datos.SetearConsulta(consulta);
                datos.setearParametro("@marca", Marca);
                datos.EjecutarLectura();

                while (datos.Lector.Read())
                {
                    Articulos aux = new Articulos();
                    // Ahora "Id" sí existe en el SELECT
                    aux.Id = (int)datos.Lector["Id"];
                    aux.codigo = (string)datos.Lector["Codigo"];
                    aux.Nombre = (string)datos.Lector["Nombre"];
                    aux.Descripcion = (string)datos.Lector["Descripcion"];

                    aux.Marca = new Marca();
                    aux.Marca.Descripcion = (string)datos.Lector["Marca"];
                    aux.Categoria = new categoria();
                    aux.Categoria.Descripcion = (string)datos.Lector["Tipo"];
                    

                    aux.Precio = (decimal)datos.Lector["Precio"];
                    aux.PrecioCosto = (decimal)datos.Lector["PrecioCosto"];
                    aux.Stock = (int)datos.Lector["Stock"];


                    lista.Add(aux);
                }

                return lista;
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

        public List<Articulos> buscarrubro(string cateogoria)
        {
            List<Articulos> lista = new List<Articulos>();
            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                string consulta = "select Codigo, Nombre, A.Descripcion Descripcion, Precio, PrecioCosto, C.Descripcion Tipo, M.Descripcion Marca, C.Descripcion Categoria, A.Id, Stock " +
                  "from ARTICULOS A, CATEGORIAS C, MARCAS M " +
                  "where A.IdCategoria = C.Id AND A.IdMarca = M.Id AND C.Descripcion = @categoria ORDER BY Nombre ASC";

                datos.SetearConsulta(consulta);
                datos.setearParametro("categoria", cateogoria);
                datos.EjecutarLectura();

                while (datos.Lector.Read())
                {
                    Articulos aux = new Articulos();
                    // Ahora "Id" sí existe en el SELECT
                    aux.Id = (int)datos.Lector["Id"];
                    aux.codigo = (string)datos.Lector["Codigo"];
                    aux.Nombre = (string)datos.Lector["Nombre"];
                    aux.Descripcion = (string)datos.Lector["Descripcion"];

                    aux.Marca = new Marca();
                    aux.Categoria = new categoria();
                    aux.Marca.Descripcion = (string)datos.Lector["Marca"];
                    aux.Categoria.Descripcion = (string)datos.Lector["Categoria"];
                    aux.Precio = (decimal)datos.Lector["Precio"];
                    aux.PrecioCosto = (decimal)datos.Lector["PrecioCosto"];
                    aux.Stock = (int)datos.Lector["Stock"];


                    lista.Add(aux);
                }

                return lista;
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

    

