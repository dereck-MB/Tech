using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace TechStore.Consola;

public record Config(string Ado, string Ef)
{
    public static Config Cargar()
    {
        string ruta = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(ruta));
        var cs = doc.RootElement.GetProperty("ConnectionStrings");
        return new Config(cs.GetProperty("Ado").GetString()!, cs.GetProperty("Ef").GetString()!);
    }
}

// Consultas sueltas que usan las demos y las pruebas (preparar datos, limpiar)
public static class Datos
{
    private static object? Escalar(string cs, string sql)
    {
        using var cn = new SqlConnection(cs);
        using var cmd = new SqlCommand(sql, cn);
        cn.Open();
        return cmd.ExecuteScalar();
    }

    private static int Entero(string cs, string sql) => Convert.ToInt32(Escalar(cs, sql));

    public static int PrimeraCategoria(string cs) => Entero(cs, "SELECT MIN(IdCategoria) FROM Categoria");

    public static int PrimerCliente(string cs) => Entero(cs, "SELECT MIN(IdCliente) FROM Cliente");

    public static int ContarVentas(string cs) => Entero(cs, "SELECT COUNT(*) FROM Venta");

    public static int ProductoConVentas(string cs) => Entero(cs, "SELECT TOP 1 IdProducto FROM DetalleVenta");

    // Productos de la carga inicial: codigos P000001... (ids contiguos)
    public static (int MinId, int Cantidad) RangoProductos(string cs)
    {
        const string filtro = "Codigo LIKE 'P[0-9]%'";
        return (Entero(cs, $"SELECT MIN(IdProducto) FROM Producto WHERE {filtro}"),
                Entero(cs, $"SELECT COUNT(*) FROM Producto WHERE {filtro}"));
    }

    public static void LimpiarBench(string cs)
    {
        using var cn = new SqlConnection(cs);
        using var cmd = new SqlCommand("DELETE FROM Producto WHERE Codigo LIKE 'BENCH%'", cn);
        cn.Open();
        cmd.ExecuteNonQuery();
    }

    public static string VersionSql(string cs)
    {
        string v = Convert.ToString(Escalar(cs, "SELECT @@VERSION")) ?? "desconocida";
        return v.Split('\n')[0].Trim();
    }
}
