using System.Data;
using System.Text;
using Microsoft.Data.SqlClient;
using TechStore.Core;

namespace TechStore.Ado;

public class ProductoRepositorioAdo : IProductoRepositorio
{
    private const string Columnas = "IdProducto, Codigo, Nombre, Precio, Stock, IdCategoria";
    private readonly string _cs;

    public ProductoRepositorioAdo(string cadenaConexion) => _cs = cadenaConexion;

    private static Producto Leer(SqlDataReader r) => new()
    {
        IdProducto = r.GetInt32(0),
        Codigo = r.GetString(1),
        Nombre = r.GetString(2),
        Precio = r.GetDecimal(3),
        Stock = r.GetInt32(4),
        IdCategoria = r.GetInt32(5)
    };

    private List<Producto> Listar(string sql, Action<SqlParameterCollection>? parametros = null)
    {
        using var cn = new SqlConnection(_cs);
        using var cmd = new SqlCommand(sql, cn);
        parametros?.Invoke(cmd.Parameters);
        cn.Open();
        using var r = cmd.ExecuteReader();
        var lista = new List<Producto>();
        while (r.Read()) lista.Add(Leer(r));
        return lista;
    }

    private static void ParametrosProducto(SqlParameterCollection p, Producto x)
    {
        p.Texto("@codigo", x.Codigo, 20);
        p.Texto("@nombre", x.Nombre, 120);
        p.Decimal("@precio", x.Precio, 10, 2);
        p.Int("@stock", x.Stock);
        p.Int("@cat", x.IdCategoria);
    }

    public List<Producto> ObtenerTodos()
        => Listar($"SELECT {Columnas} FROM Producto ORDER BY IdProducto");

    public List<Producto> ObtenerPrimeros(int cantidad)
        => Listar($"SELECT TOP (@n) {Columnas} FROM Producto ORDER BY IdProducto",
                  p => p.Int("@n", cantidad));

    public Producto? ObtenerPorId(int id)
        => Listar($"SELECT {Columnas} FROM Producto WHERE IdProducto = @id",
                  p => p.Int("@id", id)).FirstOrDefault();

    public List<Producto> Buscar(string texto, int? idCategoria)
    {
        var sql = new StringBuilder($"SELECT {Columnas} FROM Producto WHERE 1 = 1");
        bool hayTexto = !string.IsNullOrWhiteSpace(texto);
        if (hayTexto) sql.Append(" AND Nombre LIKE @texto ESCAPE '\\'");
        if (idCategoria.HasValue) sql.Append(" AND IdCategoria = @cat");
        sql.Append(" ORDER BY Nombre");

        return Listar(sql.ToString(), p =>
        {
            if (hayTexto)
            {
                string limpio = texto.Trim().Replace("\\", "\\\\").Replace("%", "\\%")
                                     .Replace("_", "\\_").Replace("[", "\\[");
                p.Texto("@texto", "%" + limpio + "%", 400);
            }
            if (idCategoria.HasValue) p.Int("@cat", idCategoria.Value);
        });
    }

    public int Agregar(Producto producto)
    {
        const string sql = @"INSERT INTO Producto (Codigo, Nombre, Precio, Stock, IdCategoria)
                             OUTPUT INSERTED.IdProducto
                             VALUES (@codigo, @nombre, @precio, @stock, @cat)";
        using var cn = new SqlConnection(_cs);
        using var cmd = new SqlCommand(sql, cn);
        ParametrosProducto(cmd.Parameters, producto);
        cn.Open();
        producto.IdProducto = Convert.ToInt32(cmd.ExecuteScalar());
        return producto.IdProducto;
    }

    public int AgregarEnBloque(List<Producto> productos)
    {
        var tabla = new DataTable();
        tabla.Columns.Add("Codigo", typeof(string));
        tabla.Columns.Add("Nombre", typeof(string));
        tabla.Columns.Add("Precio", typeof(decimal));
        tabla.Columns.Add("Stock", typeof(int));
        tabla.Columns.Add("IdCategoria", typeof(int));
        foreach (var x in productos)
            tabla.Rows.Add(x.Codigo, x.Nombre, x.Precio, x.Stock, x.IdCategoria);

        using var cn = new SqlConnection(_cs);
        cn.Open();
        using var bulk = new SqlBulkCopy(cn) { DestinationTableName = "Producto" };
        foreach (DataColumn c in tabla.Columns)
            bulk.ColumnMappings.Add(c.ColumnName, c.ColumnName);
        bulk.WriteToServer(tabla);
        return productos.Count;
    }

    public bool Actualizar(Producto producto)
    {
        const string sql = @"UPDATE Producto
                             SET Codigo = @codigo, Nombre = @nombre, Precio = @precio,
                                 Stock = @stock, IdCategoria = @cat
                             WHERE IdProducto = @id";
        using var cn = new SqlConnection(_cs);
        using var cmd = new SqlCommand(sql, cn);
        ParametrosProducto(cmd.Parameters, producto);
        cmd.Parameters.Int("@id", producto.IdProducto);
        cn.Open();
        return cmd.ExecuteNonQuery() > 0;
    }

    public bool Eliminar(int id)
    {
        using var cn = new SqlConnection(_cs);
        using var cmd = new SqlCommand("DELETE FROM Producto WHERE IdProducto = @id", cn);
        cmd.Parameters.Int("@id", id);
        cn.Open();
        try
        {
            return cmd.ExecuteNonQuery() > 0;
        }
        catch (SqlException ex) when (ex.Number == 547)   // violacion de FK
        {
            Console.WriteLine($"No se puede eliminar el producto {id}: tiene ventas registradas.");
            return false;
        }
    }

    public int AjustarPrecios(int idCategoria, decimal porcentaje)
    {
        if (porcentaje <= -100)
            throw new ArgumentOutOfRangeException(nameof(porcentaje), "El porcentaje debe ser mayor a -100.");

        const string sql = @"UPDATE Producto
                             SET Precio = ROUND(Precio * (1 + @pct / 100.0), 2)
                             WHERE IdCategoria = @cat";
        using var cn = new SqlConnection(_cs);
        using var cmd = new SqlCommand(sql, cn);
        cmd.Parameters.Decimal("@pct", porcentaje, 9, 4);
        cmd.Parameters.Int("@cat", idCategoria);
        cn.Open();
        return cmd.ExecuteNonQuery();
    }

    public List<ReporteCategoria> ReporteVentasPorCategoria(DateTime desde, DateTime hasta)
    {
        const string sql = @"SELECT c.Nombre,
                                    SUM(d.Cantidad) AS Unidades,
                                    SUM(d.Cantidad * d.PrecioUnitario) AS Total
                             FROM DetalleVenta d
                             JOIN Venta v     ON v.IdVenta = d.IdVenta
                             JOIN Producto p  ON p.IdProducto = d.IdProducto
                             JOIN Categoria c ON c.IdCategoria = p.IdCategoria
                             WHERE v.Fecha >= @desde AND v.Fecha <= @hasta
                             GROUP BY c.Nombre
                             ORDER BY c.Nombre";
        using var cn = new SqlConnection(_cs);
        using var cmd = new SqlCommand(sql, cn);
        cmd.Parameters.Fecha("@desde", desde);
        cmd.Parameters.Fecha("@hasta", hasta);
        cn.Open();
        using var r = cmd.ExecuteReader();
        var lista = new List<ReporteCategoria>();
        while (r.Read())
            lista.Add(new ReporteCategoria
            {
                Categoria = r.GetString(0),
                UnidadesVendidas = r.GetInt32(1),
                TotalVendido = r.GetDecimal(2)
            });
        return lista;
    }
}
