using System.Data;
using Microsoft.Data.SqlClient;
using TechStore.Core;

namespace TechStore.Ado;

public class VentaRepositorioAdo : IVentaRepositorio
{
    private readonly string _cs;

    public VentaRepositorioAdo(string cadenaConexion) => _cs = cadenaConexion;

    public int RegistrarVenta(int idCliente, List<(int IdProducto, int Cantidad)> items)
    {
        if (items == null || items.Count == 0)
            throw new ArgumentException("La venta debe tener al menos un producto.");

        var lineas = items.GroupBy(i => i.IdProducto)
                          .Select(g => (Id: g.Key, Cant: g.Sum(x => x.Cantidad)))
                          .ToList();
        if (lineas.Any(l => l.Cant <= 0))
            throw new ArgumentException("Las cantidades deben ser mayores a cero.");

        using var cn = new SqlConnection(_cs);
        cn.Open();
        using var tx = cn.BeginTransaction();
        try
        {
            int idVenta;
            using (var cmd = new SqlCommand(
                "INSERT INTO Venta (IdCliente) OUTPUT INSERTED.IdVenta VALUES (@cli)", cn, tx))
            {
                cmd.Parameters.Int("@cli", idCliente);
                idVenta = Convert.ToInt32(cmd.ExecuteScalar());
            }

            decimal total = 0;
            foreach (var (id, cant) in lineas)
            {
                decimal precio;
                int stock;
                // UPDLOCK: nadie mas puede descontar este stock mientras decidimos
                using (var q = new SqlCommand(
                    "SELECT Precio, Stock FROM Producto WITH (UPDLOCK, ROWLOCK) WHERE IdProducto = @id", cn, tx))
                {
                    q.Parameters.Int("@id", id);
                    using var r = q.ExecuteReader();
                    if (!r.Read())
                        throw new InvalidOperationException($"El producto {id} no existe.");
                    precio = r.GetDecimal(0);
                    stock = r.GetInt32(1);
                }

                if (stock < cant)
                    throw new InvalidOperationException(
                        $"Stock insuficiente para el producto {id}: solicitado {cant}, disponible {stock}.");

                using (var det = new SqlCommand(
                    @"INSERT INTO DetalleVenta (IdVenta, IdProducto, Cantidad, PrecioUnitario)
                      VALUES (@venta, @prod, @cant, @precio)", cn, tx))
                {
                    det.Parameters.Int("@venta", idVenta);
                    det.Parameters.Int("@prod", id);
                    det.Parameters.Int("@cant", cant);
                    det.Parameters.Decimal("@precio", precio, 10, 2);
                    det.ExecuteNonQuery();
                }

                using (var upd = new SqlCommand(
                    "UPDATE Producto SET Stock = Stock - @cant WHERE IdProducto = @prod", cn, tx))
                {
                    upd.Parameters.Int("@cant", cant);
                    upd.Parameters.Int("@prod", id);
                    upd.ExecuteNonQuery();
                }

                total += cant * precio;
            }

            using (var fin = new SqlCommand(
                "UPDATE Venta SET Total = @total WHERE IdVenta = @venta", cn, tx))
            {
                fin.Parameters.Decimal("@total", total, 12, 2);
                fin.Parameters.Int("@venta", idVenta);
                fin.ExecuteNonQuery();
            }

            tx.Commit();
            return idVenta;
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }
}
