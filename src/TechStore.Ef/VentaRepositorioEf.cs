using TechStore.Core;

namespace TechStore.Ef;

public class VentaRepositorioEf : IVentaRepositorio
{
    private readonly string _cs;

    public VentaRepositorioEf(string cadenaConexion) => _cs = cadenaConexion;

    public int RegistrarVenta(int idCliente, List<(int IdProducto, int Cantidad)> items)
    {
        if (items == null || items.Count == 0)
            throw new ArgumentException("La venta debe tener al menos un producto.");

        var lineas = items.GroupBy(i => i.IdProducto)
                          .Select(g => (Id: g.Key, Cant: g.Sum(x => x.Cantidad)))
                          .ToList();
        if (lineas.Any(l => l.Cant <= 0))
            throw new ArgumentException("Las cantidades deben ser mayores a cero.");

        using var db = new TechStoreContext(_cs);
        using var tx = db.Database.BeginTransaction();
        try
        {
            var venta = new Venta { IdCliente = idCliente };
            db.Ventas.Add(venta);
            db.SaveChanges();

            decimal total = 0;
            foreach (var (id, cant) in lineas)
            {
                var producto = db.Productos.Find(id)
                    ?? throw new InvalidOperationException($"El producto {id} no existe.");

                if (producto.Stock < cant)
                    throw new InvalidOperationException(
                        $"Stock insuficiente para el producto {id}: solicitado {cant}, disponible {producto.Stock}.");

                producto.Stock -= cant;
                db.DetallesVenta.Add(new DetalleVenta
                {
                    IdVenta = venta.IdVenta,
                    IdProducto = id,
                    Cantidad = cant,
                    PrecioUnitario = producto.Precio
                });
                total += cant * producto.Precio;
            }

            venta.Total = total;
            db.SaveChanges();
            tx.Commit();
            return venta.IdVenta;
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }
}
